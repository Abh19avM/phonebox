namespace PhoneBox.Agent;

/// <summary>A calendar of this Mac's Calendar app (any account added to macOS: iCloud, Google, Exchange, CalDAV).</summary>
public sealed record MacCalendarInfo(string Id, string Title, string Account, string? Color);

/// <summary>One event as the calendar reader writes it: an all-day event's times are midnight UTC of its days, as for iCalendar feeds.</summary>
public sealed record MacCalendarEvent(string Calendar, string Title, long Start, long End, bool AllDay, string? Location);

/// <summary>What the settings page shows when it lists this Mac's calendars.</summary>
public sealed record MacCalendarList(string State, string? Why, IReadOnlyList<MacCalendarInfo> Calendars);

/// <summary>The calendars of this Mac's Calendar app (<see cref="MacCalendars"/> on macOS; not registered elsewhere).</summary>
public interface IMacCalendars
{
    /// <summary>The calendars, for the settings page; <paramref name="ask"/> lets macOS ask the person for access.</summary>
    Task<MacCalendarList> ListAsync(bool ask, CancellationToken ct);

    /// <summary>The events of these calendars between the two times (Unix milliseconds); throws with a message the settings page can show.</summary>
    Task<IReadOnlyList<MacCalendarEvent>> EventsAsync(IReadOnlyCollection<string> ids, long fromMs, long toMs, CancellationToken ct);
}

/// <summary>The "mac-calendar:" calendar source addresses, and the states the settings page shows, on every platform.</summary>
public static class MacCalendarSource
{
    /// <summary>A calendar source's address is "mac-calendar:" and the calendar's identifier.</summary>
    public const string Scheme = "mac-calendar:";

    public const string Allowed = "allowed", NotAllowed = "not-allowed", Undecided = "undecided", Unavailable = "unavailable";

    public static bool IsMacSource(string? url) => url?.Trim().StartsWith(Scheme, StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>The calendar identifier of a "mac-calendar:" address, or null.</summary>
    public static string? IdOf(string? url) => IsMacSource(url) && url!.Trim()[Scheme.Length..].Trim() is { Length: > 0 } id ? id : null;

    /// <summary>What the settings page shows where there is no Calendar app to read.</summary>
    public static MacCalendarList NotHere { get; } = new(Unavailable, "only on macOS", []);
}
