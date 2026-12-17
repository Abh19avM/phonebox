using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

namespace PhoneBox.Agent;

/// <summary>
/// Linux extended virtual display backend:
/// - X11: creates a mode via cvt + xrandr on an unused/virtual output and captures via ffmpeg x11grab.
/// - Wayland: supports wlroots/Sway (swaymsg create_output), Hyprland (hyprctl output create headless),
///   and reports clear guidance when a compositor requires a portal/virtual output.
/// </summary>
internal sealed partial class LinuxVirtualDisplay : IVirtualDisplayBackend
{
    private string? _activeOutput;
    private string? _addedModeName;
    private string? _waylandBackend;

    public VirtualDisplayProbe Probe()
    {
        if (!OperatingSystem.IsLinux())
            return new VirtualDisplayProbe(false, false, "linux", null, "Linux only.");

        if (IsWayland())
        {
            if (HasTool("hyprctl"))
                return new VirtualDisplayProbe(true, true, "linux-hyprland", "Hyprland headless output");
            if (HasTool("swaymsg"))
                return new VirtualDisplayProbe(true, true, "linux-sway", "Sway headless output");
            return new VirtualDisplayProbe(true, false, "linux-wayland", null,
                "Wayland session detected. Use an X11 session, Hyprland, or Sway for automatic virtual outputs (or enable a PipeWire/xdg-desktop-portal virtual screen).");
        }

        if (!HasTool("xrandr"))
            return new VirtualDisplayProbe(true, false, "linux-x11", null, "Install xrandr (and xdotool for touch input).");

        var xrandrOut = Run("xrandr", "--query");
        var outputs = ParseXrandrOutputs(xrandrOut);
        var candidate = PickVirtualOrDisconnectedOutput(outputs);
        if (candidate is null)
            return new VirtualDisplayProbe(true, false, "linux-x11", null,
                "No disconnected or VIRTUAL xrandr output found. Enable xserver-xorg-video-dummy or vkms kernel module.");

        return new VirtualDisplayProbe(true, true, "linux-x11", $"xrandr ({candidate})");
    }

    public Task<(DisplayBounds? Bounds, string? Error)> AttachAsync(int width, int height, int fps, CancellationToken ct)
    {
        if (!OperatingSystem.IsLinux())
            return Task.FromResult<(DisplayBounds?, string?)>((null, "Linux virtual display is only supported on Linux."));

        if (IsWayland())
            return AttachWaylandAsync(width, height);

        return AttachX11Async(width, height, fps);
    }

    public Task DetachAsync(CancellationToken ct)
    {
        if (!OperatingSystem.IsLinux())
            return Task.CompletedTask;

        if (_waylandBackend == "hyprland" && _activeOutput is not null)
        {
            Run("hyprctl", $"output remove {_activeOutput}");
        }
        else if (_activeOutput is not null)
        {
            Run("xrandr", $"--output {_activeOutput} --off");
            if (_addedModeName is not null)
            {
                Run("xrandr", $"--delmode {_activeOutput} {_addedModeName}");
                Run("xrandr", $"--rmmode {_addedModeName}");
            }
        }

        _activeOutput = null;
        _addedModeName = null;
        _waylandBackend = null;
        return Task.CompletedTask;
    }

    public string[] BuildFfmpegArgs(DisplayBounds bounds, MonitorConfig cfg)
    {
        var display = Environment.GetEnvironmentVariable("DISPLAY");
        if (string.IsNullOrWhiteSpace(display)) display = ":0";
        var bitrate = $"{cfg.BitrateMbps}M";
        return
        [
            "-hide_banner", "-loglevel", "error",
            "-f", "x11grab",
            "-framerate", cfg.Fps.ToString(),
            "-video_size", $"{bounds.Width}x{bounds.Height}",
            "-i", $"{display}+{bounds.X},{bounds.Y}",
            "-c:v", "libx264",
            "-preset", "ultrafast",
            "-tune", "zerolatency",
            "-profile:v", "baseline",
            "-pix_fmt", "yuv420p",
            "-x264-params", "slices=1:sliced-threads=0",
            "-g", cfg.Fps.ToString(),
            "-b:v", bitrate,
            "-maxrate", bitrate,
            "-bufsize", bitrate,
            "-f", "h264",
            "pipe:1"
        ];
    }

    public void InjectInput(DisplayBounds bounds, MonitorInputEvent input)
    {
        if (!OperatingSystem.IsLinux()) return;

        var nx = Math.Clamp(input.X, 0.0, 1.0);
        var ny = Math.Clamp(input.Y, 0.0, 1.0);
        var px = (int)Math.Round(bounds.X + nx * bounds.Width);
        var py = (int)Math.Round(bounds.Y + ny * bounds.Height);

        if (HasTool("xdotool"))
        {
            var btn = input.Button == 2 ? "3" : "1";
            switch (input.Type)
            {
                case "move":
                    Run("xdotool", $"mousemove --sync {px} {py}");
                    break;
                case "down":
                    Run("xdotool", $"mousemove --sync {px} {py} mousedown {btn}");
                    break;
                case "up":
                    Run("xdotool", $"mousemove --sync {px} {py} mouseup {btn}");
                    break;
                case "scroll":
                    var scrollBtn = input.DeltaY >= 0 ? "4" : "5";
                    Run("xdotool", $"mousemove --sync {px} {py} click {scrollBtn}");
                    break;
            }
        }
    }

    private Task<(DisplayBounds? Bounds, string? Error)> AttachX11Async(int width, int height, int fps)
    {
        var query = Run("xrandr", "--query");
        var outputs = ParseXrandrOutputs(query);
        var primary = outputs.FirstOrDefault(o => o.Connected && o.Primary) ?? outputs.FirstOrDefault(o => o.Connected);
        var target = PickVirtualOrDisconnectedOutput(outputs);
        if (target is null)
            return Task.FromResult<(DisplayBounds?, string?)>((null, "No disconnected or VIRTUAL xrandr output available."));

        var cvtOut = Run("cvt", $"{width} {height} {fps}");
        var parsed = ParseCvtModeline(cvtOut);
        if (parsed is null)
            return Task.FromResult<(DisplayBounds?, string?)>((null, "Could not generate modeline with cvt."));

        var (modeName, modeParams) = parsed.Value;
        Run("xrandr", $"--newmode {modeName} {modeParams}");
        Run("xrandr", $"--addmode {target} {modeName}");

        var posArg = primary is not null ? $"--right-of {primary.Name}" : "--pos 0x0";
        Run("xrandr", $"--output {target} --mode {modeName} {posArg}");

        _activeOutput = target;
        _addedModeName = modeName;

        var updated = ParseXrandrOutputs(Run("xrandr", "--query")).FirstOrDefault(o => o.Name == target);
        var bounds = updated is { Width: > 0, Height: > 0 }
            ? new DisplayBounds(updated.X, updated.Y, updated.Width, updated.Height, target)
            : new DisplayBounds((primary?.X ?? 0) + (primary?.Width ?? 1920), 0, width, height, target);
        return Task.FromResult<(DisplayBounds?, string?)>((bounds, null));
    }

    private Task<(DisplayBounds? Bounds, string? Error)> AttachWaylandAsync(int width, int height)
    {
        if (HasTool("hyprctl"))
        {
            Run("hyprctl", $"output create headless PHONEBOX");
            Run("hyprctl", $"keyword monitor PHONEBOX,{width}x{height}@60,auto,1");
            _activeOutput = "PHONEBOX";
            _waylandBackend = "hyprland";
            return Task.FromResult<(DisplayBounds?, string?)>((new DisplayBounds(0, 0, width, height, "PHONEBOX"), null));
        }

        if (HasTool("swaymsg"))
        {
            Run("swaymsg", "create_output");
            _waylandBackend = "sway";
            return Task.FromResult<(DisplayBounds?, string?)>((new DisplayBounds(0, 0, width, height, "HEADLESS-1"), null));
        }

        return Task.FromResult<(DisplayBounds?, string?)>((null,
            "Automatic virtual display on this Wayland compositor is not available; switch to X11, Hyprland, or Sway."));
    }

    internal sealed record XrandrOutput(string Name, bool Connected, bool Primary, int X, int Y, int Width, int Height);

    internal static List<XrandrOutput> ParseXrandrOutputs(string text)
    {
        var list = new List<XrandrOutput>();
        foreach (var raw in text.Split('\n'))
        {
            var m = XrandrLineRegex().Match(raw);
            if (!m.Success) continue;
            var name = m.Groups["name"].Value;
            var connected = m.Groups["state"].Value == "connected";
            var primary = m.Groups["primary"].Success;
            int w = 0, h = 0, x = 0, y = 0;
            if (m.Groups["w"].Success)
            {
                int.TryParse(m.Groups["w"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out w);
                int.TryParse(m.Groups["h"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out h);
                int.TryParse(m.Groups["x"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out x);
                int.TryParse(m.Groups["y"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out y);
            }
            list.Add(new XrandrOutput(name, connected, primary, x, y, w, h));
        }
        return list;
    }

    internal static string? PickVirtualOrDisconnectedOutput(IReadOnlyList<XrandrOutput> outputs) =>
        outputs.FirstOrDefault(o => o.Name.StartsWith("VIRTUAL", StringComparison.OrdinalIgnoreCase))?.Name
        ?? outputs.FirstOrDefault(o => !o.Connected)?.Name;

    internal static (string ModeName, string Params)? ParseCvtModeline(string cvtOutput)
    {
        foreach (var line in cvtOutput.Split('\n'))
        {
            var trimmed = line.Trim();
            if (!trimmed.StartsWith("Modeline ", StringComparison.OrdinalIgnoreCase)) continue;
            var rest = trimmed["Modeline ".Length..].Trim();
            var m = ModelineRegex().Match(rest);
            if (!m.Success) continue;
            return (m.Groups["name"].Value, m.Groups["params"].Value.Trim());
        }
        return null;
    }

    private static bool IsWayland() =>
        !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY"))
        || string.Equals(Environment.GetEnvironmentVariable("XDG_SESSION_TYPE"), "wayland", StringComparison.OrdinalIgnoreCase);

    private static bool HasTool(string name)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo("which", name)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            });
            p?.WaitForExit(1500);
            return p?.ExitCode == 0;
        }
        catch { return false; }
    }

    private static string Run(string file, string args)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo(file, args)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            });
            if (p is null) return "";
            var stdout = p.StandardOutput.ReadToEnd();
            p.WaitForExit(3000);
            return stdout;
        }
        catch { return ""; }
    }

    [GeneratedRegex(@"^(?<name>\S+)\s+(?<state>connected|disconnected)(?<primary>\s+primary)?(?:\s+(?<w>\d+)x(?<h>\d+)\+(?<x>-?\d+)\+(?<y>-?\d+))?")]
    private static partial Regex XrandrLineRegex();

    [GeneratedRegex("^\"(?<name>[^\"]+)\"\\s+(?<params>.+)$")]
    private static partial Regex ModelineRegex();
}
