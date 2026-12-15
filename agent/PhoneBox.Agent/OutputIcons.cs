using System.Security.Cryptography;
using System.Text.Json;

namespace PhoneBox.Agent;

// Output selection widgets can share a picture, but never overwrite each other's choices. The device id stays
// in the widget options. Only a content hash becomes a filename, in its own folder below the shortcut icons.
internal sealed class OutputIcons(string directory)
{
    private readonly ShortcutIconUploads _uploads = new(directory);

    public string? Save(string? contentType, byte[]? bytes, out string id)
    {
        id = bytes is null ? "" : Convert.ToHexStringLower(SHA256.HashData(bytes));
        return _uploads.Save(id, contentType, bytes);
    }

    // A draft upload becomes available to the panel only when the settings referencing it are saved.
    public (byte[] Bytes, string ContentType)? Read(string id, AgentConfig config) =>
        IsPicture(id) && Pictures(config).Contains(id) ? _uploads.Read(id) : null;

    public void Cleanup(AgentConfig config) => _uploads.Cleanup(() => Pictures(config));

    private static bool IsPicture(string? id) => id is { Length: 64 } && id.All(char.IsAsciiHexDigitLower);

    private static IEnumerable<string> Pictures(AgentConfig config)
    {
        foreach (var widget in config.Widgets(includeDisabledCards: true))
        {
            if (widget.Type != "audio-outputs" || widget.Options is null
                || !widget.Options.TryGetValue("outputIcons", out var icons) || icons.ValueKind != JsonValueKind.Object) continue;
            foreach (var entry in icons.EnumerateObject())
                if (entry.Value.ValueKind == JsonValueKind.String && entry.Value.GetString() is { } id && IsPicture(id))
                    yield return id;
        }
    }
}
