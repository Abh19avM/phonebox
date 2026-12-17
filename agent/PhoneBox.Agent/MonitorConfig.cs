namespace PhoneBox.Agent;

/// <summary>
/// Settings for using the connected Android phone/tablet as a true extended secondary monitor
/// over USB or Wi-Fi.
/// </summary>
public sealed class MonitorConfig
{
    public const int MinWidth = 640, MaxWidth = 3840, DefaultWidth = 1920;
    public const int MinHeight = 480, MaxHeight = 2160, DefaultHeight = 1080;
    public const int MinFps = 10, MaxFps = 60, DefaultFps = 30;
    public const int MinBitrateMbps = 2, MaxBitrateMbps = 30, DefaultBitrateMbps = 8;

    /// <summary>Whether the secondary monitor feature is currently turned on from the PC.</summary>
    public bool Enabled { get; set; }

    /// <summary>Virtual display width in pixels (rounded to an even number for H.264).</summary>
    public int Width { get; set; } = DefaultWidth;

    /// <summary>Virtual display height in pixels (rounded to an even number for H.264).</summary>
    public int Height { get; set; } = DefaultHeight;

    /// <summary>Target capture/stream frames per second.</summary>
    public int Fps { get; set; } = DefaultFps;

    /// <summary>Target H.264 bitrate in Mbps.</summary>
    public int BitrateMbps { get; set; } = DefaultBitrateMbps;

    /// <summary>Whether touch/drag events on the phone move/click the cursor on the extended display.</summary>
    public bool TouchInput { get; set; } = true;

    /// <summary>Keep the phone/tablet screen awake while Secondary Monitor mode is active.</summary>
    public bool AlwaysOnPhone { get; set; } = true;

    /// <summary>Normalizes values into valid H.264 and display bounds.</summary>
    public void Normalize()
    {
        Width = Math.Clamp(Width, MinWidth, MaxWidth) & ~1;
        Height = Math.Clamp(Height, MinHeight, MaxHeight) & ~1;
        Fps = Math.Clamp(Fps, MinFps, MaxFps);
        BitrateMbps = Math.Clamp(BitrateMbps, MinBitrateMbps, MaxBitrateMbps);
    }
}
