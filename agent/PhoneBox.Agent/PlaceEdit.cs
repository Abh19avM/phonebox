using System.Globalization;
using System.Text.Json;

namespace PhoneBox.Agent;

/// <summary>
/// A widget's place on the landscape grid, changed on the phone (Settings › Display › "Resize cards on the
/// phone"). Like <see cref="ChecklistEdit"/>, a narrow write into the saved settings: the phone names a widget by id and
/// sends four numbers, the agent checks them against the same grid and minimum size the settings page and
/// <c>Config.NormalizePages</c> use, and only that widget's W and H change: x and y must be the widget's own (resize only; a move is refused). Nothing else is read from the request.
/// Kept separate from the HTTP endpoint so the rules can be tested directly.
/// </summary>
public static class PlaceEdit
{
    /// <summary>The place the phone based its drag on: the saved x, y, w and h of the widget in the settings the panel last applied.</summary>
    public sealed record Base(int X, int Y, int W, int H);

    /// <summary>Four whole numbers as the phone sends them, or null when one is missing or malformed.</summary>
    public static Base? ParseBase(string? x, string? y, string? w, string? h) =>
        TryNumber(x, out var bx) && TryNumber(y, out var by) && TryNumber(w, out var bw) && TryNumber(h, out var bh) ? new(bx, by, bw, bh) : null;

    public sealed record Result(int Status, string? Error = null, string? Version = null, GridPlace? Place = null);

    /// <summary>The largest number accepted before the range checks, so a long digit string can't overflow the parse.</summary>
    private const int MaxDigits = 3;

    private static bool TryNumber(string? s, out int n)
    {
        n = 0;
        return s is { Length: > 0 and <= MaxDigits } && int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out n);
    }

    /// <summary>True when two places share a cell.</summary>
    public static bool Overlaps(int ax, int ay, int aw, int ah, int bx, int by, int bw, int bh) =>
        ax < bx + bw && bx < ax + aw && ay < by + bh && by < ay + ah;

    /// <param name="expectedVersion">The settings version the phone's layout came from. An older one is a conflict and none
    /// is refused: the new place is only ever checked against the layout the phone showed.</param>
    /// <param name="basedOn">The widget's saved place the drag started from. The version alone is only the panel's last
    /// applied number (a recovery path can advance it without the layout), so a widget that is not as the phone drew it is a
    /// conflict: a stale layout is never written over another editor's size.</param>
    /// <param name="minSize">The smallest size of a widget type; null: the built-in catalog's. The endpoint passes the plugin-aware
    /// lookup, so a plugin widget keeps the minimum its manifest names, as in the settings page.</param>
    public static Result Apply(ConfigStore cfg, string pageId, string widgetId, string? x, string? y, string? w, string? h,
        long? expectedVersion, Base? basedOn, Func<AgentConfig, string, (int MinW, int MinH)>? minSize = null)
    {
        if (expectedVersion is not { } version) return new(400, "version is missing");
        if (basedOn is null) return new(400, "the place the resize started from is missing");
        if (!TryNumber(x, out var nx) || !TryNumber(y, out var ny) || !TryNumber(w, out var nw) || !TryNumber(h, out var nh))
            return new(400, "x, y, w and h must be whole numbers");

        // Work on a copy: the live config is shared, and a save may still refuse.
        var (current, liveVersion) = cfg.GetLive();
        // the switch is the agent's own: a phone that was never allowed to edit can't, whatever it sends
        if (!current.Display.PhoneCardEdit) return new(403, "editing cards on the phone is off");
        var copy = JsonSerializer.Deserialize<AgentConfig>(JsonSerializer.Serialize(current, ConfigStore.WriteOpts), ConfigStore.WriteOpts);
        var page = copy?.Pages?.FirstOrDefault(p => p.Id == pageId);
        var widget = page?.Widgets?.FirstOrDefault(c => c.Id == widgetId);
        if (page is null || widget is null) return new(404, "widget not found");
        if (widget.X != basedOn.X || widget.Y != basedOn.Y || widget.W != basedOn.W || widget.H != basedOn.H) return new(409, ConfigStore.Conflict);
        // resize only: the card keeps its corner. Moving is not part of this write.
        if (widget.X != nx || widget.Y != ny) return new(400, "only the size can change");
        if (widget.LandscapeHidden == true) return new(400, "widget is not on the landscape layout");

        // the 12 x 6 grid of a phone; a tablet shows more rows only with Settings > Display > More rows on a tablet, the same
        // limit the settings page's editor uses. A card below row 6 would show on no phone.
        var rows = current.Display.TabletRows ? Catalog.MaxRows : Catalog.Rows;
        var (minW, minH) = minSize is null ? Catalog.MinSize(widget.Type) : minSize(current, widget.Type);
        if (nw < Math.Min(minW, Catalog.Cols) || nw > Catalog.Cols) return new(400, "width out of range");
        if (nh < Math.Min(minH, rows) || nh > rows) return new(400, "height out of range");
        if (nx + nw > Catalog.Cols || ny + nh > rows) return new(400, "place is outside the grid");
        // the settings page refuses to drop a widget onto another one; so does this
        if ((page!.Widgets ?? []).Any(o => !ReferenceEquals(o, widget) && o.LandscapeHidden != true
                && Overlaps(nx, ny, nw, nh, o.X, o.Y, o.W, o.H)))
            return new(400, "place overlaps another widget");

        if (version != liveVersion) return new(409, ConfigStore.Conflict);
        var place = new GridPlace { X = nx, Y = ny, W = nw, H = nh };
        if (widget.W == nw && widget.H == nh)
            return new(200, null, liveVersion.ToString(CultureInfo.InvariantCulture), place);
        (widget.W, widget.H) = (nw, nh);
        var err = cfg.Save(JsonSerializer.Serialize(copy, ConfigStore.WriteOpts), version, out var savedVersion);
        if (err == ConfigStore.Conflict) return new(409, err);
        return err is null ? new(200, null, savedVersion.ToString(CultureInfo.InvariantCulture), place) : new(400, err);
    }
}
