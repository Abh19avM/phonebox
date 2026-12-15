using Microsoft.AspNetCore.Http.Features;
using Microsoft.Net.Http.Headers;

namespace PhoneBox.Agent;

/// <summary>
/// The plugin routes (#40). <c>/api/plugins/*</c> manage plugins for the settings page and answer on the local port only:
/// they are not in <see cref="Lan.AllowedOverLan"/> or the USB link's list, and Program.cs adds a local-port filter on
/// top. <c>GET /api/plugin</c> serves an enabled plugin's bundle to the phone: it is the one plugin route in
/// <see cref="Lan.AllowedOverLan"/> (an exact path, so nothing under it or beside it is).
/// Errors carry a code for the settings page to translate and, at most, a name from inside the plugin: never an
/// exception message or a path on this computer.
/// </summary>
public static class PluginApi
{
    /// <summary>Maps the plugin routes. They answer only on <paramref name="localPort"/> (the settings page's port): any
    /// other port gets a 404, on top of RequestGate keeping them off the phone's ports.</summary>
    public static void Map(IEndpointRouteBuilder app, int localPort)
    {
        var routes = app.MapGroup("/api/plugins").AddEndpointFilter(async (c, next) =>
            c.HttpContext.Connection.LocalPort == localPort ? await next(c) : Results.NotFound());
        routes.MapGet("", (PluginStore store, ConfigStore config) => List(store, config));
        routes.MapPost("/install", (HttpRequest req, PluginStore store, CancellationToken ct) => Install(req, store, ct));
        routes.MapPost("/install/{token}", (string token, string? sha256, PluginStore store, ConfigStore config) => Confirm(token, sha256, store, config));
        routes.MapDelete("/install/{token}", (string token, PluginStore store) => Discard(token, store));
        routes.MapPost("/rescan", (PluginStore store, ConfigStore config) => Rescan(store, config));
        routes.MapPost("/{id}/approve", (string id, string? sha256, PluginStore store, ConfigStore config) => Approve(id, sha256, store, config));
        routes.MapPost("/{id}/enable", (string id, string? sha256, PluginStore store, ConfigStore config) => Enable(id, sha256, store, config));
        routes.MapPost("/{id}/disable", (string id, PluginStore store, ConfigStore config) => Disable(id, store, config));
        routes.MapDelete("/{id}", (string id, PluginStore store, ConfigStore config) => Remove(id, store, config));
        // the phone's route: on every port the request gate lets it through (RequestGate and Lan.AllowedOverLan decide who may
        // ask; the store decides what is served)
        app.MapGet("/api/plugin", (HttpContext ctx, PluginStore store, ConfigStore config) => WriteBundle(ctx, store, config));
    }

    /// <summary>The settings page's list: each plugin, its status and what it reads.</summary>
    public static IResult List(PluginStore store, ConfigStore config) => Results.Json(ListBody(store, config, null, config.VersionText, false));

    private static object ListBody(PluginStore store, ConfigStore config, string? before, string? version, bool saveFailed)
    {
        var approvals = config.Get().Plugins;
        return new
        {
            plugins = store.Entries.Select(e => Describe(store, e, approvals)),
            limits = new { maxPlugins = PluginStore.MaxPlugins, maxZipBytes = PluginPackage.MaxZipBytes },
            version,
            before,
            saveFailed,
        };
    }

    private static object Describe(PluginStore store, PluginEntry e, IReadOnlyDictionary<string, PluginApproval> approvals)
    {
        approvals.TryGetValue(e.Id, out var a);
        return new
        {
            id = e.Id,
            status = StatusName(store.StatusOf(e, approvals)),
            problem = e.Problem is { } p ? new { code = p.Code, detail = p.Detail } : null,
            plugin = e.Plugin is { } plugin ? Summary(plugin) : null,
            approved = a is null ? null : new { a.Enabled, a.Version, a.Sha256, reads = new { a.Reads.Push, a.Reads.State } },
        };
    }

    private static string StatusName(PluginStatus s) => s switch
    {
        PluginStatus.Invalid => "invalid", PluginStatus.NotApproved => "notApproved", PluginStatus.Changed => "changed",
        PluginStatus.On => "on", _ => "off",
    };

    /// <summary>What the user reviews: who made it, what it reads and the widgets it adds.</summary>
    public static object Summary(LoadedPlugin p)
    {
        var m = p.Manifest;
        return new
        {
            m.Id, m.Name, m.Description, m.Version, m.Author, m.License, m.Homepage, m.MinPhoneBox, m.Api,
            sha256 = p.Hash,
            rev = p.Rev,
            icon = PluginBundle.IconUri(p),
            reads = new
            {
                push = m.ReadsPush,
                state = m.ReadsState,
                personal = m.ReadsState.Where(PluginIds.PersonalStateFields.Contains),
            },
            locales = m.Locales,
            strings = p.Strings,
            files = p.Files.Count,
            bytes = p.Files.Values.Sum(b => (long)b.Length),
            widgets = m.Widgets.Select(w => new
            {
                w.Id, type = PluginIds.WidgetType(m.Id, w.Id), w.Name, w.Desc, w.W, w.H, w.MinW, w.MinH,
                options = w.Options.Select(o => o.Raw),
            }),
        };
    }

    /// <summary>
    /// POST /api/plugins/install: a .zip as the body (application/zip or application/octet-stream), or a folder as
    /// multipart/form-data whose file names are the browser's relative paths. Checks it completely and answers the review;
    /// nothing is installed until <see cref="Confirm"/>.
    /// </summary>
    public static async Task<IResult> Install(HttpRequest req, PluginStore store, CancellationToken ct)
    {
        if (req.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
            limit.MaxRequestBodySize = PluginPackage.MaxZipBytes + 256 * 1024;
        if (req.ContentLength > PluginPackage.MaxZipBytes + 256 * 1024) return Problem(new PluginProblem("package.zipTooLarge"), 413);
        try
        {
            SortedDictionary<string, byte[]> files;
            if (req.HasFormContentType)
            {
                var form = await req.ReadFormAsync(new Microsoft.AspNetCore.Http.Features.FormOptions
                {
                    MultipartBodyLengthLimit = PluginPackage.MaxZipBytes,
                    ValueCountLimit = PluginPackage.MaxZipEntries,
                    KeyLengthLimit = 256,
                }, ct);
                if (form.Files.Count == 0) return Problem(new PluginProblem("package.empty"));
                if (form.Files.Count > PluginPackage.MaxZipEntries) return Problem(new PluginProblem("package.tooManyFiles"));
                var streams = form.Files.Select(f => (f.FileName, f.OpenReadStream())).ToList();
                try { files = PluginPackage.FromUploads(streams); }
                finally { foreach (var (_, s) in streams) s.Dispose(); }
            }
            else if (req.ContentType is { } type && (type.StartsWith("application/zip", StringComparison.OrdinalIgnoreCase)
                || type.StartsWith("application/x-zip", StringComparison.OrdinalIgnoreCase)
                || type.StartsWith("application/octet-stream", StringComparison.OrdinalIgnoreCase)))
            {
                var zip = await ReadCapped(req.Body, PluginPackage.MaxZipBytes, ct);
                if (zip is null) return Problem(new PluginProblem("package.zipTooLarge"), 413);
                files = PluginPackage.FromZip(zip);
            }
            else return Problem(new PluginProblem("package.badUpload"), 415);
            var review = store.Stage(files);
            return Results.Json(new
            {
                token = review.Token,
                plugin = Summary(review.Plugin),
                update = review.Existing is null ? null : new
                {
                    installed = review.Existing.Plugin is { } old ? new { old.Manifest.Version, old.Manifest.Author, reads = new { push = old.Manifest.ReadsPush, state = old.Manifest.ReadsState } } : null,
                    approved = review.Approval is { } a ? new { a.Version, reads = new { a.Reads.Push, a.Reads.State } } : null,
                    authorChanged = review.Existing.Plugin is { } o && o.Manifest.Author != review.Plugin.Manifest.Author,
                    downgrade = review.Existing.Plugin is { } d && PluginIds.CompareSemVer(review.Plugin.Manifest.Version, d.Manifest.Version) < 0,
                    readsAdded = Added(review.Plugin.Manifest, review.Approval, review.Existing.Plugin?.Manifest),
                    filesAdded = review.FilesAdded, filesChanged = review.FilesChanged, filesRemoved = review.FilesRemoved,
                },
            });
        }
        catch (PluginException ex) { return Problem(ex.Problem); }
        catch (BadHttpRequestException) { return Problem(new PluginProblem("package.zipTooLarge"), 413); }
        catch (InvalidDataException) { return Problem(new PluginProblem("package.badUpload")); }
    }

    /// <summary>The reads the new version has that the approved one (or else the installed one) did not.</summary>
    private static object Added(PluginManifest next, PluginApproval? approved, PluginManifest? installed)
    {
        var push = approved?.Reads.Push ?? installed?.ReadsPush ?? [];
        var state = approved?.Reads.State ?? installed?.ReadsState ?? [];
        return new { push = next.ReadsPush.Except(push), state = next.ReadsState.Except(state) };
    }

    private static async Task<byte[]?> ReadCapped(Stream body, int max, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[64 * 1024];
        int n;
        while ((n = await body.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + n > max) return null;
            buffer.Write(chunk, 0, n);
        }
        return buffer.ToArray();
    }

    /// <summary>POST /api/plugins/install/{token}?sha256=: installs what the review showed, switched off.</summary>
    public static IResult Confirm(string token, string? sha256, PluginStore store, ConfigStore config) =>
        Run(config, () => store.ConfirmInstall(token, sha256));

    /// <summary>DELETE /api/plugins/install/{token}: forgets a staged upload.</summary>
    public static IResult Discard(string token, PluginStore store) =>
        store.Discard(token) ? Results.Ok(new { ok = true }) : Problem(new PluginProblem("install.expired"), 404);

    public static IResult Approve(string id, string? sha256, PluginStore store, ConfigStore config) => Run(config, () => store.Approve(id, sha256));

    public static IResult Enable(string id, string? sha256, PluginStore store, ConfigStore config) => Run(config, () => store.SetEnabled(id, true, sha256));

    public static IResult Disable(string id, PluginStore store, ConfigStore config) => Run(config, () => store.SetEnabled(id, false, null));

    public static IResult Remove(string id, PluginStore store, ConfigStore config) => Run(config, () => store.Remove(id));

    /// <summary>A rescan switches off a plugin whose files changed, which writes config.json: the answer is the list and
    /// the versions, as for <see cref="Run"/>, and <c>saveFailed</c> when that switch-off could not be saved (the list is
    /// still what was read; a changed plugin is not served meanwhile, as its files no longer match the approval).</summary>
    public static IResult Rescan(PluginStore store, ConfigStore config)
    {
        using var scope = config.TrackPluginVersions();
        var saved = store.Rescan();
        var v = scope.Versions;
        return Results.Json(ListBody(store, config, v?.Before, v?.After, !saved));
    }

    /// <summary>
    /// Runs a change. Every change rewrites config.json, which moves the settings version on, so the answer carries the
    /// version the change started from and the one it ended at, taken by the configuration store under its own lock (as
    /// text, like the other routes: it is beyond what a JavaScript number holds exactly). The settings page takes the new
    /// version only when the one it loaded is <c>before</c>; a Settings save that came in around the change is not part of
    /// that pair, so the page's next Save is still refused as a conflict. A refused change writes nothing and says no version.
    /// </summary>
    private static IResult Run(ConfigStore config, Action action)
    {
        using var scope = config.TrackPluginVersions();
        try
        {
            action();
            var v = scope.Versions;
            return Results.Ok(new { ok = true, version = v?.After, before = v?.Before });
        }
        catch (PluginException ex) { return Problem(ex.Problem, ex.Problem.Code is "plugin.notFound" or "install.expired" ? 404 : 400); }
    }

    private static IResult Problem(PluginProblem p, int status = 400) =>
        Results.Json(new { error = p.Code, detail = p.Detail }, statusCode: status);

    /// <summary>
    /// GET /api/plugin?id=&amp;v=&amp;lang=: an enabled plugin's bundle, cached for good (the revision is in the address).
    /// Every refusal is the same bare 404 with the same headers, so a caller learns nothing about which plugins exist.
    /// </summary>
    public static async Task WriteBundle(HttpContext ctx, PluginStore store, ConfigStore config)
    {
        var q = ctx.Request.Query;
        var bytes = q["id"].Count == 1 && q["v"].Count == 1 && q["lang"].Count <= 1
            ? store.Bundle(q["id"].ToString(), q["v"].ToString(), q["lang"].Count == 1 ? q["lang"].ToString() : null, config.Get(),
                ctx.Request.Headers["X-PhoneBox-Device"].ToString())
            : null;
        ctx.Response.Headers[HeaderNames.XContentTypeOptions] = "nosniff";
        if (bytes is null)
        {
            ctx.Response.StatusCode = StatusCodes.Status404NotFound;
            ctx.Response.Headers.CacheControl = "no-store";
            return;
        }
        ctx.Response.StatusCode = StatusCodes.Status200OK;
        ctx.Response.Headers.CacheControl = "private, max-age=31536000, immutable";
        ctx.Response.ContentType = "application/json; charset=utf-8";
        ctx.Response.ContentLength = bytes.Length;
        await ctx.Response.Body.WriteAsync(bytes, ctx.RequestAborted);
    }
}
