using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace PhoneBox.Agent;

public enum PluginStatus { Invalid, NotApproved, Changed, Off, On }

/// <summary>One plugin in <c>/api/config</c> for a phone: the revision to fetch and the widgets of it that phone uses.
/// No path, author, name or approval data.</summary>
public sealed record PluginAnnouncement(string Id, string Rev, int Api, IReadOnlyList<string> Widgets);

/// <summary>One folder under <c>&lt;config dir&gt;/plugins</c>: the plugin it holds, or why it was refused.</summary>
/// <param name="FilesHash">The hash of the files read, also when they then failed a check; null when they could not be
/// read at all (a file held open), which is not a change.</param>
public sealed record PluginEntry(string Folder, LoadedPlugin? Plugin, PluginProblem? Problem, string? FilesHash = null)
{
    public string Id => Plugin?.Manifest.Id ?? Folder;
}

/// <summary>
/// The installed plugins (#40, stage 1; docs/PLUGINS-DESIGN.md): folders under <c>&lt;config dir&gt;/plugins/&lt;id&gt;</c>,
/// read into memory with every check applied, and the user's approval of each in config.json. A plugin is installed
/// switched off; it is served to the phone only while it is on and its files still hash to what the user approved.
/// Install, approve, switch, remove and rescan run one at a time; the bundle is served from the in-memory snapshot,
/// never from the disk.
/// </summary>
public sealed class PluginStore
{
    public const int MaxPlugins = 30;
    public const int MaxStaged = 5;
    public static readonly TimeSpan StagedFor = TimeSpan.FromHours(1);
    public const string StagingFolder = ".staging";
    private const string PreviousSuffix = ".previous";

    private readonly string _dir;
    private readonly ConfigStore _config;
    private readonly ILogger _log;
    private readonly string _agentVersion;
    private readonly TimeProvider _time;
    private readonly Lock _gate = new();
    private readonly Dictionary<string, (LoadedPlugin Plugin, DateTimeOffset At)> _staged = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<(string Rev, string Lang), byte[]> _bundles = new();
    private volatile IReadOnlyList<PluginEntry> _entries = [];

    public PluginStore(string configDir, ConfigStore config, ILogger<PluginStore> log, string? agentVersion = null, TimeProvider? time = null)
    {
        _dir = Path.Combine(configDir, "plugins");
        _config = config;
        _log = log;
        _agentVersion = agentVersion ?? AppPaths.Version;
        _time = time ?? TimeProvider.System;
        // a plugin folder that cannot be read, or a damaged approval, must never stop the agent
        try
        {
            if (Directory.Exists(Path.Combine(_dir, StagingFolder))) DeleteTree(Path.Combine(_dir, StagingFolder));
            RecoverPrevious();
            Rescan();
        }
        catch (Exception ex) { _log.LogError("plugins: could not be read: {Error}", ex.Message); }
    }

    public IReadOnlyList<PluginEntry> Entries => _entries;

    public PluginEntry? Find(string id) => _entries.FirstOrDefault(e => e.Plugin is not null && e.Problem is null && e.Id == id);

    public PluginStatus StatusOf(PluginEntry e, IReadOnlyDictionary<string, PluginApproval> approvals)
    {
        if (e.Problem is not null || e.Plugin is null) return PluginStatus.Invalid;
        if (!approvals.TryGetValue(e.Id, out var a) || a.Sha256.Length == 0) return PluginStatus.NotApproved;
        if (a.Sha256 != e.Plugin.Hash) return PluginStatus.Changed;
        return a.Enabled ? PluginStatus.On : PluginStatus.Off;
    }

    /// <summary>An install stopped between its two moves leaves <c>&lt;id&gt;.previous</c>: put it back when the new folder
    /// is not there, else it is a leftover of a finished swap.</summary>
    private void RecoverPrevious()
    {
        if (!Directory.Exists(_dir)) return;
        foreach (var previous in new DirectoryInfo(_dir).EnumerateDirectories("*" + PreviousSuffix, new EnumerationOptions { AttributesToSkip = 0 }))
        {
            var id = previous.Name[..^PreviousSuffix.Length];
            try
            {
                var target = Path.Combine(_dir, id);
                if (PluginIds.ValidId(id) && !PluginPackage.IsLink(previous) && !Directory.Exists(target) && !PluginPackage.IsLink(new DirectoryInfo(target)))
                    Directory.Move(previous.FullName, target);
                else DeleteTree(previous.FullName);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _log.LogWarning("plugins: could not tidy {Folder}: {Error}", previous.Name, ex.Message);
            }
        }
    }

    /// <summary>Reads every plugin folder again and switches off any plugin whose files no longer match its approval.
    /// False when that switch-off (or the check that nothing needed it) could not be saved: the list is read all the same.</summary>
    public bool Rescan()
    {
        lock (_gate)
        {
            var entries = new List<PluginEntry>();
            if (Directory.Exists(_dir))
            {
                var folders = new DirectoryInfo(_dir).EnumerateDirectories("*", new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = true })
                    .Where(d => d.Name != StagingFolder && !d.Name.EndsWith(PreviousSuffix, StringComparison.Ordinal))
                    .OrderBy(d => d.Name, StringComparer.Ordinal);
                foreach (var folder in folders)
                {
                    var entry = Read(folder);
                    if (entry.Problem is null && entries.Count(x => x.Problem is null) >= MaxPlugins)
                        entry = entry with { Plugin = null, Problem = new PluginProblem("plugin.tooMany") };
                    if (entry.Problem is { } problem) _log.LogWarning("plugins: {Folder} not loaded: {Problem}", PluginManifestParser.Clip(folder.Name), problem);
                    entries.Add(entry);
                }
            }
            _entries = entries;
            _bundles.Clear();
            var error = _config.UpdatePlugins(approvals =>
            {
                var changed = false;
                foreach (var (id, a) in approvals)
                {
                    if (!a.Enabled) continue;
                    // only a folder that is gone, or files that read fine and hash to something else, switch it off for
                    // good; a folder that could not be read this time (a file held open) is simply not served meanwhile
                    var e = entries.FirstOrDefault(x => x.Id == id);
                    if (e is null || (e.FilesHash is not null && e.FilesHash != a.Sha256))
                    {
                        a.Enabled = false;
                        changed = true;
                        _log.LogWarning("plugins: {Id} switched off: its files are missing or changed since they were approved", id);
                    }
                }
                return changed ? approvals : null;
            });
            if (error is not null) _log.LogError("plugins: could not save: {Error}", error);
            return error is null;
        }
    }

    private PluginEntry Read(DirectoryInfo folder)
    {
        if (!PluginIds.ValidId(folder.Name)) return new PluginEntry(folder.Name, null, new PluginProblem("plugin.badFolderName"));
        if (PluginPackage.IsLink(folder)) return new PluginEntry(folder.Name, null, new PluginProblem("package.link", folder.Name), Changed);
        SortedDictionary<string, byte[]> files;
        try { files = PluginPackage.FromDirectory(folder.FullName); }
        // what is on disk breaks a rule (a link, a name, a size) that the approved files kept: that is a change
        catch (PluginException ex) { return new PluginEntry(folder.Name, null, ex.Problem, Changed); }
        catch (Exception ex)
        {
            _log.LogWarning("plugins: {Folder} could not be read: {Error}", folder.Name, ex.Message);
            return new PluginEntry(folder.Name, null, new PluginProblem("plugin.unreadable"));
        }
        var hash = PluginPackage.Hash(files);
        try
        {
            var plugin = PluginPackage.Load(files);
            if (plugin.Manifest.Id != folder.Name) return new PluginEntry(folder.Name, null, new PluginProblem("plugin.folderMismatch", plugin.Manifest.Id), hash);
            if (TooNew(plugin.Manifest) is { } problem) return new PluginEntry(folder.Name, plugin, problem, hash);
            return new PluginEntry(folder.Name, plugin, null, hash);
        }
        catch (PluginException ex) { return new PluginEntry(folder.Name, null, ex.Problem, hash); }
        catch (Exception ex)
        {
            _log.LogWarning("plugins: {Folder} could not be read: {Error}", folder.Name, ex.Message);
            return new PluginEntry(folder.Name, null, new PluginProblem("plugin.unreadable"));
        }
    }

    /// <summary>A files hash that matches no approval: files that could be listed but not collected.</summary>
    private const string Changed = "changed";

    private PluginProblem? TooNew(PluginManifest m) =>
        m.MinPhoneBox is { } min && PluginIds.ValidSemVer(_agentVersion) && PluginIds.CompareSemVer(min, _agentVersion) > 0
            ? new PluginProblem("plugin.needsNewer", min) : null;

    /// <summary>What the review dialog shows before an install or update.</summary>
    public sealed record Review(string Token, LoadedPlugin Plugin, PluginEntry? Existing, PluginApproval? Approval,
        int FilesAdded, int FilesChanged, int FilesRemoved);

    /// <summary>Checks an uploaded plugin completely and keeps it in memory for the user to review. Nothing is written to
    /// the plugins folder until <see cref="ConfirmInstall"/>.</summary>
    public Review Stage(SortedDictionary<string, byte[]> files)
    {
        var plugin = PluginPackage.Load(files);
        if (TooNew(plugin.Manifest) is { } problem) throw new PluginException(problem);
        lock (_gate)
        {
            var existing = _entries.FirstOrDefault(e => e.Id == plugin.Manifest.Id);
            if (existing is null && _entries.Count(e => e.Problem is null) >= MaxPlugins) throw new PluginException("plugin.tooMany");
            var now = _time.GetUtcNow();
            foreach (var old in _staged.Where(s => now - s.Value.At > StagedFor).Select(s => s.Key).ToList()) _staged.Remove(old);
            while (_staged.Count >= MaxStaged) _staged.Remove(_staged.MinBy(s => s.Value.At).Key);
            var token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
            _staged[token] = (plugin, now);
            var before = existing?.Plugin?.Files ?? new Dictionary<string, byte[]>();
            var added = plugin.Files.Keys.Count(k => !before.ContainsKey(k));
            var changed = plugin.Files.Count(f => before.TryGetValue(f.Key, out var b) && !b.AsSpan().SequenceEqual(f.Value));
            var removed = before.Keys.Count(k => !plugin.Files.ContainsKey(k));
            _config.Get().Plugins.TryGetValue(plugin.Manifest.Id, out var approval);
            return new Review(token, plugin, existing, approval?.Clone(), added, changed, removed);
        }
    }

    /// <summary>A staged plugin, if the token is still valid.</summary>
    public LoadedPlugin? Staged(string token)
    {
        lock (_gate)
            return _staged.TryGetValue(token, out var s) && _time.GetUtcNow() - s.At <= StagedFor ? s.Plugin : null;
    }

    public bool Discard(string token)
    {
        lock (_gate) return _staged.Remove(token);
    }

    /// <summary>
    /// Installs a staged plugin that the user reviewed: <paramref name="sha256"/> must be the hash the review showed. The
    /// folder replaces any older one atomically (the old one kept as <c>&lt;id&gt;.previous</c> until the swap succeeds),
    /// and the plugin is recorded as approved and switched off.
    /// </summary>
    public void ConfirmInstall(string token, string? sha256)
    {
        lock (_gate)
        {
            if (!_staged.TryGetValue(token, out var staged) || _time.GetUtcNow() - staged.At > StagedFor)
                throw new PluginException("install.expired");
            var plugin = staged.Plugin;
            if (sha256 != plugin.Hash) throw new PluginException("install.hashMismatch");
            var id = plugin.Manifest.Id;
            var target = Path.Combine(_dir, id);
            var previous = target + PreviousSuffix;
            // checked again here: two uploads staged side by side must not both take the last free place
            var replaces = Directory.Exists(target) || Directory.Exists(previous) || _entries.Any(e => e.Id == id);
            if (!replaces && _entries.Count(e => e.Problem is null) >= MaxPlugins) throw new PluginException("plugin.tooMany");
            CreatePrivateDirectory(_dir);
            var staging = Path.Combine(_dir, StagingFolder, token);
            try
            {
                // a failed earlier attempt may have left the installed version in <id>.previous: put it back first, and
                // never delete it before a new version is in place
                if (Directory.Exists(previous) && !PluginPackage.IsLink(new DirectoryInfo(previous)))
                {
                    if (Directory.Exists(target) || File.Exists(target)) throw new IOException("both the plugin and its previous version are there");
                    Directory.Move(previous, target);
                }
                else if (PluginPackage.IsLink(new DirectoryInfo(previous))) DeleteTree(previous);
                CreatePrivateDirectory(Path.Combine(_dir, StagingFolder));
                WriteFiles(staging, plugin.Files);
                var hadOld = false;
                if (PluginPackage.IsLink(new DirectoryInfo(target))) DeleteTree(target);
                else if (Directory.Exists(target)) { Directory.Move(target, previous); hadOld = true; }
                try { Directory.Move(staging, target); }
                catch when (hadOld) { Directory.Move(previous, target); throw; }
                if (hadOld) DeleteTree(previous);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _log.LogError("plugins: installing {Id} failed: {Error}", id, ex.Message);
                try { if (Directory.Exists(staging)) DeleteTree(staging); } catch (Exception) { }
                Rescan(); // what is on disk now, whatever the failure left
                throw new PluginException("install.writeFailed");
            }
            _staged.Remove(token);
            string? error;
            try
            {
                error = _config.UpdatePlugins(approvals =>
                {
                    approvals[id] = Approval(plugin, enabled: false);
                    return approvals;
                });
            }
            finally { Rescan(); }
            if (error is not null) throw new PluginException("plugin.saveFailed");
        }
    }

    /// <summary>Records the user's approval of a plugin as it is on disk now (one copied in by hand, or changed since):
    /// <paramref name="sha256"/> must be the hash they reviewed. It stays off until switched on.</summary>
    public void Approve(string id, string? sha256)
    {
        lock (_gate)
        {
            var e = Find(id) ?? throw new PluginException("plugin.notFound");
            if (sha256 != e.Plugin!.Hash) throw new PluginException("install.hashMismatch");
            Save(approvals => { approvals[id] = Approval(e.Plugin, enabled: false); return approvals; });
        }
    }

    /// <summary>Switches a plugin on or off. On needs the approval to match the files, and <paramref name="sha256"/> (what
    /// the page showed) to match both.</summary>
    public void SetEnabled(string id, bool on, string? sha256)
    {
        lock (_gate)
        {
            if (!PluginIds.ValidId(id)) throw new PluginException("plugin.notFound");
            var approvals = _config.Get().Plugins;
            if (!on)
            {
                if (!approvals.ContainsKey(id)) throw new PluginException("plugin.notFound");
                Save(a => { if (!a[id].Enabled) return null; a[id].Enabled = false; return a; });
                return;
            }
            var e = _entries.FirstOrDefault(x => x.Id == id) ?? throw new PluginException("plugin.notFound");
            switch (StatusOf(e, approvals))
            {
                case PluginStatus.Invalid: throw new PluginException(e.Problem ?? new PluginProblem("plugin.invalid"));
                case PluginStatus.NotApproved: throw new PluginException("plugin.notApproved");
                case PluginStatus.Changed: throw new PluginException("plugin.changed");
            }
            if (sha256 != e.Plugin!.Hash) throw new PluginException("install.hashMismatch");
            Save(a => { if (a[id].Enabled) return null; a[id].Enabled = true; return a; });
        }
    }

    /// <summary>Deletes a plugin's folder (a link is removed, never what it points to) and its approval.</summary>
    public void Remove(string id)
    {
        lock (_gate)
        {
            if (!PluginIds.ValidId(id)) throw new PluginException("plugin.notFound");
            var path = Path.Combine(_dir, id);
            var exists = Directory.Exists(path) || PluginPackage.IsLink(new DirectoryInfo(path));
            if (!exists && !_config.Get().Plugins.ContainsKey(id)) throw new PluginException("plugin.notFound");
            try { if (exists) DeleteTree(path); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _log.LogError("plugins: removing {Id} failed: {Error}", id, ex.Message);
                throw new PluginException("plugin.removeFailed");
            }
            foreach (var t in _staged.Where(s => s.Value.Plugin.Manifest.Id == id).Select(s => s.Key).ToList()) _staged.Remove(t);
            // the folder is gone: the snapshot follows it even when the approval cannot be saved
            try { Save(a => a.Remove(id) ? a : null); }
            finally { Rescan(); }
        }
    }

    private void Save(Func<Dictionary<string, PluginApproval>, Dictionary<string, PluginApproval>?> change)
    {
        if (_config.UpdatePlugins(change) is not null) throw new PluginException("plugin.saveFailed");
    }

    private static PluginApproval Approval(LoadedPlugin p, bool enabled) => new()
    {
        Enabled = enabled, Version = p.Manifest.Version, Sha256 = p.Hash,
        Reads = new PluginReads { Push = [.. p.Manifest.ReadsPush], State = [.. p.Manifest.ReadsState] },
    };

    /// <summary>
    /// The bundle the phone gets for <paramref name="id"/>, or null in every other case alike: a malformed or unknown id,
    /// a plugin that is off, changed or not approved, another revision, a language PhoneBox does not have, or no widget of
    /// it on an enabled page of the phone that asks (a Smart Stack's cards included). Served from memory.
    /// </summary>
    public byte[]? Bundle(string? id, string? rev, string? lang, AgentConfig config, string? deviceId = null)
    {
        if (!PluginIds.ValidId(id) || rev is null || rev.Length != 16 || !rev.All(char.IsAsciiHexDigitLower)) return null;
        if (lang is not null && !PluginIds.Languages.Contains(lang)) return null;
        var e = Find(id!);
        if (e is null || StatusOf(e, config.Plugins) != PluginStatus.On || e.Plugin!.Rev != rev) return null;
        var plugin = e.Plugin;
        var used = UsedOn(config, deviceId);
        if (!plugin.Manifest.Widgets.Any(x => used.Contains((id!, x.Id)))) return null;
        // keyed by the strings the bundle holds, so a plugin with English only is built once however many languages ask
        // at most a few dozen kept (30 plugins, up to 25 chains each, up to 1 MB apiece would not fit): when the table is full it
        // starts over, and a bundle is built again from memory on the next ask
        if (_bundles.Count >= MaxBundles) _bundles.Clear();
        return _bundles.GetOrAdd((plugin.Hash, PluginBundle.ChainKey(plugin, lang)), _ => PluginBundle.Build(plugin, lang));
    }

    private const int MaxBundles = 48;

    /// <summary>The widgets on the enabled pages that phone shows (all pages for no device, as the settings page's own preview
    /// asks), with the enabled cards of a Smart Stack.</summary>
    private static HashSet<(string Plugin, string Widget)> UsedOn(AgentConfig config, string? deviceId) =>
        UsedWidgets(config.PagesFor(deviceId).Where(p => p.Enabled).SelectMany(p => p.Widgets ?? []).SelectMany(w =>
            new[] { w }.Concat(StackWidgets.Children(w).Where(c => c.Enabled).Select(c => new WidgetConfig { Type = c.Type }))));

    /// <summary>The (plugin id, widget id) pairs the given widgets use.</summary>
    private static HashSet<(string Plugin, string Widget)> UsedWidgets(IEnumerable<WidgetConfig> widgets)
    {
        var used = new HashSet<(string, string)>();
        foreach (var w in widgets)
            if (PluginIds.TryParseWidgetType(w.Type, out var p, out var wid)) used.Add((p, wid));
        return used;
    }

    /// <summary>
    /// What <c>/api/config</c> tells a phone about plugins: only the plugins that are on, whose files still match the
    /// approval, and that a widget on an enabled page of <em>this</em> phone uses (a Smart Stack's cards included), with
    /// the widgets it uses. The same test as <see cref="Bundle"/>, narrowed to the phone's own pages. A plugin that is off,
    /// changed, not approved or unused is not named at all, so the phone cannot tell it from one that is not installed.
    /// </summary>
    /// <summary>
    /// The smallest size of a widget: a plugin widget's own <c>minW</c> and <c>minH</c> while its plugin is on (what the
    /// settings page enforces from <see cref="PluginCatalog"/>), else the built-in catalog's.
    /// </summary>
    public (int MinW, int MinH) MinSize(AgentConfig config, string type)
    {
        if (PluginIds.IsWidgetType(type))
            foreach (var e in _entries)
            {
                if (e.Plugin is not { } plugin || e.Problem is not null || StatusOf(e, config.Plugins) != PluginStatus.On) continue;
                foreach (var w in plugin.Manifest.Widgets)
                    if (PluginIds.WidgetType(plugin.Manifest.Id, w.Id) == type) return (w.MinW, w.MinH);
            }
        return Catalog.MinSize(type);
    }

    public IReadOnlyList<PluginAnnouncement> Announce(AgentConfig config, string? deviceId)
    {
        var used = UsedOn(config, deviceId);
        var result = new List<PluginAnnouncement>();
        foreach (var e in _entries)
        {
            if (e.Plugin is not { } plugin || e.Problem is not null || StatusOf(e, config.Plugins) != PluginStatus.On) continue;
            var widgets = plugin.Manifest.Widgets.Select(w => w.Id).Where(w => used.Contains((plugin.Manifest.Id, w))).ToList();
            if (widgets.Count > 0) result.Add(new PluginAnnouncement(plugin.Manifest.Id, plugin.Rev, plugin.Manifest.Api, widgets));
        }
        return result;
    }

    private static void WriteFiles(string root, IReadOnlyDictionary<string, byte[]> files)
    {
        if (Directory.Exists(root)) DeleteTree(root);
        CreatePrivateDirectory(root);
        var full = Path.GetFullPath(root) + Path.DirectorySeparatorChar;
        foreach (var (rel, bytes) in files)
        {
            var path = Path.GetFullPath(Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar)));
            // the names were checked already (PluginPackage.ValidPath); this is the last word on staying inside
            if (!path.StartsWith(full, StringComparison.Ordinal)) throw new PluginException("package.badName", rel);
            var parent = Path.GetDirectoryName(path)!;
            if (!Directory.Exists(parent)) CreatePrivateDirectory(parent);
            using var stream = AppPaths.CreatePrivate(path);
            stream.Write(bytes);
        }
    }

    private static void CreatePrivateDirectory(string path)
    {
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(path);
        else Directory.CreateDirectory(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    /// <summary>Deletes a folder and what is in it without following links: a link (a symlink or a junction) is removed
    /// itself, and what it points to is left alone.</summary>
    internal static void DeleteTree(string path)
    {
        var info = new DirectoryInfo(path);
        if (PluginPackage.IsLink(info))
        {
            try { Directory.Delete(path); }
            catch (IOException) { File.Delete(path); }
            return;
        }
        if (!info.Exists) return;
        foreach (var item in info.EnumerateFileSystemInfos("*", new EnumerationOptions { AttributesToSkip = 0 }))
        {
            if (item is DirectoryInfo sub) DeleteTree(sub.FullName);
            else
            {
                // never through a file link: changing its attributes would change its target's
                if (!PluginPackage.IsLink(item) && item.Attributes.HasFlag(FileAttributes.ReadOnly)) item.Attributes &= ~FileAttributes.ReadOnly;
                item.Delete();
            }
        }
        Directory.Delete(path);
    }
}
