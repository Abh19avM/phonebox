namespace PhoneBox.Agent;

/// <summary>
/// Shared helpers for the WorkBuddy usage reads. The whole-home aggregates
/// (model-usage-transcripts.json) are no longer read anywhere: the phone asks for one
/// task's own usage through /api/work/usage instead (see <see cref="WorkBuddyTaskUsage"/>).
/// What survives here is the model-name clip both readers share.
/// </summary>
public static class WorkBuddyUsage
{
    // A model's name is a name, not a sentence, and the panel draws it on one line; a longer string
    // in that field is something else wearing it, and is clipped the way a step's subject is.
    internal const int MaxModelName = 40;

    /// <summary>A model's name as the card draws it. The field is free text for a custom model, so a
    /// name that reads as a path or a URL (a backslash, a drive letter, a leading / or ~, a "scheme:/",
    /// or more than one slash) keeps only its last segment, as the change summary keeps only a file's
    /// own name; control characters are dropped; and the result is clipped to one line. A
    /// "vendor/model" name, with its one slash, is left whole.</summary>
    internal static string Clip(string name)
    {
        if (name.Contains('\\') || name.StartsWith('/') || name.StartsWith('~') || name.Contains(":/", StringComparison.Ordinal)
            || name.Count(c => c == '/') > 1 || (name.Length >= 2 && name[1] == ':' && char.IsAsciiLetter(name[0])))
            name = name[(name.LastIndexOfAny(['/', '\\', ':']) + 1)..];
        if (name.Any(char.IsControl)) name = new string(name.Where(c => !char.IsControl(c)).ToArray());
        if (name.Length <= MaxModelName) return name;
        // never split a surrogate pair at the cut
        var cut = char.IsHighSurrogate(name[MaxModelName - 1]) ? MaxModelName - 1 : MaxModelName;
        return name[..cut] + "…";
    }
}
