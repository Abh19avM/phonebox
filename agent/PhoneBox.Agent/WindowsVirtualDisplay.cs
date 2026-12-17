using System.Diagnostics;
using System.Runtime.InteropServices;

namespace PhoneBox.Agent;

/// <summary>
/// Windows extended virtual display backend using Microsoft's Indirect Display Driver (IddCx) model
/// (e.g. Virtual Display Driver / MttVDD, IddSampleDriver, Parsec VDD), Win32 DisplaySettings,
/// gdigrab H.264 capture, and SendInput virtual-desktop pointer injection.
/// </summary>
internal sealed class WindowsVirtualDisplay : IVirtualDisplayBackend
{
    private const string InstallGuideHint =
        "Install a Windows Indirect Display Driver (IddCx) such as Virtual Display Driver (MttVDD) or IddSampleDriver, then toggle Secondary Monitor on.";

    private static readonly string[] KnownVirtualNames =
    [
        "Virtual Display Driver",
        "MttVDD",
        "IddSampleDriver",
        "Indirect Display",
        "Parsec Virtual Display",
        "USB Mobile Monitor",
        "Amyuni"
    ];

    private string? _attachedDeviceName;
    private bool _attachedByUs;

    public VirtualDisplayProbe Probe()
    {
        if (!OperatingSystem.IsWindows())
            return new VirtualDisplayProbe(false, false, "windows-idd", null, "Windows only.");

        var (deviceName, driverDesc, _) = FindVirtualDisplayDevice();
        if (deviceName is not null)
            return new VirtualDisplayProbe(true, true, "windows-idd", driverDesc ?? deviceName);

        var pnpDriver = ProbeInstalledIddDriver();
        if (pnpDriver is not null)
            return new VirtualDisplayProbe(true, true, "windows-idd", pnpDriver);

        return new VirtualDisplayProbe(true, false, "windows-idd", null, InstallGuideHint);
    }

    public Task<(DisplayBounds? Bounds, string? Error)> AttachAsync(int width, int height, int fps, CancellationToken ct)
    {
        if (!OperatingSystem.IsWindows())
            return Task.FromResult<(DisplayBounds?, string?)>((null, "Windows virtual display is only supported on Windows."));

        var (deviceName, _, alreadyAttached) = FindVirtualDisplayDevice();
        if (deviceName is null)
            return Task.FromResult<(DisplayBounds?, string?)>((null, InstallGuideHint));

        var primary = GetPrimaryBounds();
        var posX = primary?.Width ?? 1920;
        var posY = 0;

        var dm = new DEVMODE
        {
            dmSize = (short)Marshal.SizeOf<DEVMODE>(),
            dmFields = DM_POSITION | DM_PELSWIDTH | DM_PELSHEIGHT,
            dmPositionX = posX,
            dmPositionY = posY,
            dmPelsWidth = width,
            dmPelsHeight = height
        };

        var rc = ChangeDisplaySettingsEx(deviceName, ref dm, IntPtr.Zero, CDS_UPDATEREGISTRY | CDS_NORESET, IntPtr.Zero);
        if (rc == DISP_CHANGE_SUCCESSFUL)
        {
            ChangeDisplaySettingsEx(null, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero);
            _attachedDeviceName = deviceName;
            _attachedByUs = !alreadyAttached;
        }
        else if (!alreadyAttached)
        {
            // Ask Windows CCD topology to extend onto the disconnected virtual output, then retry sizing it.
            SetDisplayConfig(0, IntPtr.Zero, 0, IntPtr.Zero, SDC_APPLY | SDC_TOPOLOGY_EXTEND | SDC_ALLOW_CHANGES);
            rc = ChangeDisplaySettingsEx(deviceName, ref dm, IntPtr.Zero, CDS_UPDATEREGISTRY | CDS_NORESET, IntPtr.Zero);
            if (rc == DISP_CHANGE_SUCCESSFUL)
            {
                ChangeDisplaySettingsEx(null, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero);
                _attachedDeviceName = deviceName;
                _attachedByUs = true;
            }
            else if (GetDeviceBounds(deviceName) is null)
            {
                return Task.FromResult<(DisplayBounds?, string?)>((null,
                    $"Could not attach virtual display {deviceName} (ChangeDisplaySettingsEx returned {rc}). In VDD Control, make sure at least 1 virtual display is added/enabled."));
            }
        }

        var bounds = GetDeviceBounds(deviceName) ?? new DisplayBounds(posX, posY, width, height, deviceName);
        return Task.FromResult<(DisplayBounds?, string?)>((bounds, null));
    }

    public Task DetachAsync(CancellationToken ct)
    {
        if (!OperatingSystem.IsWindows() || _attachedDeviceName is null)
            return Task.CompletedTask;

        if (_attachedByUs)
        {
            var dm = new DEVMODE
            {
                dmSize = (short)Marshal.SizeOf<DEVMODE>(),
                dmFields = DM_POSITION | DM_PELSWIDTH | DM_PELSHEIGHT,
                dmPelsWidth = 0,
                dmPelsHeight = 0
            };
            ChangeDisplaySettingsEx(_attachedDeviceName, ref dm, IntPtr.Zero, CDS_UPDATEREGISTRY | CDS_NORESET, IntPtr.Zero);
            ChangeDisplaySettingsEx(null, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero);
        }

        _attachedDeviceName = null;
        _attachedByUs = false;
        return Task.CompletedTask;
    }

    public string[] BuildFfmpegArgs(DisplayBounds bounds, MonitorConfig cfg)
    {
        var bitrate = $"{cfg.BitrateMbps}M";
        return
        [
            "-hide_banner", "-loglevel", "error",
            "-fflags", "nobuffer",
            "-flags", "low_delay",
            "-f", "gdigrab",
            "-framerate", cfg.Fps.ToString(),
            "-offset_x", bounds.X.ToString(),
            "-offset_y", bounds.Y.ToString(),
            "-video_size", $"{bounds.Width}x{bounds.Height}",
            "-draw_mouse", "1",
            "-i", "desktop",
            "-c:v", "libx264",
            "-preset", "ultrafast",
            "-tune", "zerolatency",
            "-profile:v", "baseline",
            "-pix_fmt", "yuv420p",
            "-x264-params", "slices=1:sliced-threads=0",
            "-bf", "0",
            "-sc_threshold", "0",
            "-g", Math.Max(15, cfg.Fps / 2).ToString(),
            "-b:v", bitrate,
            "-maxrate", bitrate,
            "-bufsize", $"{Math.Max(1, cfg.BitrateMbps / 2)}M",
            "-flush_packets", "1",
            "-f", "h264",
            "pipe:1"
        ];
    }

    public void InjectInput(DisplayBounds bounds, MonitorInputEvent input)
    {
        if (!OperatingSystem.IsWindows()) return;

        var nx = Math.Clamp(input.X, 0.0, 1.0);
        var ny = Math.Clamp(input.Y, 0.0, 1.0);
        var px = bounds.X + nx * bounds.Width;
        var py = bounds.Y + ny * bounds.Height;

        var vx = GetSystemMetrics(SM_XVIRTUALSCREEN);
        var vy = GetSystemMetrics(SM_YVIRTUALSCREEN);
        var vw = Math.Max(1, GetSystemMetrics(SM_CXVIRTUALSCREEN));
        var vh = Math.Max(1, GetSystemMetrics(SM_CYVIRTUALSCREEN));

        var absX = (int)Math.Round((px - vx) * 65535.0 / vw);
        var absY = (int)Math.Round((py - vy) * 65535.0 / vh);

        uint flags = MOUSEEVENTF_ABSOLUTE | MOUSEEVENTF_VIRTUALDESK | MOUSEEVENTF_MOVE;
        uint mouseData = 0;

        switch (input.Type)
        {
            case "down":
                flags |= input.Button == 2 ? MOUSEEVENTF_RIGHTDOWN : MOUSEEVENTF_LEFTDOWN;
                break;
            case "up":
                flags |= input.Button == 2 ? MOUSEEVENTF_RIGHTUP : MOUSEEVENTF_LEFTUP;
                break;
            case "scroll":
                flags |= MOUSEEVENTF_WHEEL;
                mouseData = unchecked((uint)(input.DeltaY * 120));
                break;
        }

        var inp = new INPUT
        {
            type = INPUT_MOUSE,
            mi = new MOUSEINPUT
            {
                dx = absX,
                dy = absY,
                mouseData = mouseData,
                dwFlags = flags
            }
        };
        SendInput(1, [inp], Marshal.SizeOf<INPUT>());
    }

    internal static bool IsKnownVirtualAdapterName(string? name) =>
        !string.IsNullOrWhiteSpace(name)
        && KnownVirtualNames.Any(k => name.Contains(k, StringComparison.OrdinalIgnoreCase));

    private static (string? DeviceName, string? DriverDesc, bool Attached) FindVirtualDisplayDevice()
    {
        var dd = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
        for (uint i = 0; EnumDisplayDevices(null, i, ref dd, 0); i++)
        {
            if (IsKnownVirtualAdapterName(dd.DeviceString))
            {
                var attached = (dd.StateFlags & DISPLAY_DEVICE_ATTACHED_TO_DESKTOP) != 0;
                return (dd.DeviceName, dd.DeviceString, attached);
            }
            dd = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
        }
        return (null, null, false);
    }

    private static string? ProbeInstalledIddDriver()
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo("pnputil", "/enum-devices /class Display")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            });
            if (p is null) return null;
            var output = p.StandardOutput.ReadToEnd();
            p.WaitForExit(2000);
            foreach (var line in output.Split('\n'))
            {
                var trimmed = line.Trim();
                if (IsKnownVirtualAdapterName(trimmed))
                    return trimmed;
            }
        }
        catch { }
        return null;
    }

    private static DisplayBounds? GetPrimaryBounds()
    {
        var dd = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
        for (uint i = 0; EnumDisplayDevices(null, i, ref dd, 0); i++)
        {
            if ((dd.StateFlags & DISPLAY_DEVICE_PRIMARY_DEVICE) != 0)
                return GetDeviceBounds(dd.DeviceName);
            dd = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
        }
        return null;
    }

    private static DisplayBounds? GetDeviceBounds(string deviceName)
    {
        var dm = new DEVMODE { dmSize = (short)Marshal.SizeOf<DEVMODE>() };
        if (!EnumDisplaySettings(deviceName, ENUM_CURRENT_SETTINGS, ref dm))
            return null;
        if (dm.dmPelsWidth <= 0 || dm.dmPelsHeight <= 0)
            return null;
        return new DisplayBounds(dm.dmPositionX, dm.dmPositionY, dm.dmPelsWidth, dm.dmPelsHeight, deviceName);
    }

    private const int ENUM_CURRENT_SETTINGS = -1;
    private const int DISPLAY_DEVICE_ATTACHED_TO_DESKTOP = 0x1;
    private const int DISPLAY_DEVICE_PRIMARY_DEVICE = 0x4;
    private const int CDS_UPDATEREGISTRY = 0x00000001;
    private const int CDS_NORESET = 0x10000000;
    private const int DISP_CHANGE_SUCCESSFUL = 0;
    private const int DM_POSITION = 0x00000020;
    private const int DM_PELSWIDTH = 0x00080000;
    private const int DM_PELSHEIGHT = 0x00100000;
    private const uint SDC_TOPOLOGY_EXTEND = 0x00000004;
    private const uint SDC_APPLY = 0x00000080;
    private const uint SDC_ALLOW_CHANGES = 0x00000400;

    private const int SM_XVIRTUALSCREEN = 76;
    private const int SM_YVIRTUALSCREEN = 77;
    private const int SM_CXVIRTUALSCREEN = 78;
    private const int SM_CYVIRTUALSCREEN = 79;

    private const int INPUT_MOUSE = 0;
    private const uint MOUSEEVENTF_MOVE = 0x0001;
    private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
    private const uint MOUSEEVENTF_LEFTUP = 0x0004;
    private const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
    private const uint MOUSEEVENTF_RIGHTUP = 0x0010;
    private const uint MOUSEEVENTF_WHEEL = 0x0800;
    private const uint MOUSEEVENTF_VIRTUALDESK = 0x4000;
    private const uint MOUSEEVENTF_ABSOLUTE = 0x8000;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplayDevices(string? lpDevice, uint iDevNum, ref DISPLAY_DEVICE lpDisplayDevice, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplaySettings(string lpszDeviceName, int iModeNum, ref DEVMODE lpDevMode);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int ChangeDisplaySettingsEx(string? lpszDeviceName, ref DEVMODE lpDevMode, IntPtr hwnd, int dwflags, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int ChangeDisplaySettingsEx(string? lpszDeviceName, IntPtr lpDevMode, IntPtr hwnd, int dwflags, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern int SetDisplayConfig(uint numPathArrayElements, IntPtr pathArray, uint numModeInfoArrayElements, IntPtr modeInfoArray, uint flags);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, [In] INPUT[] pInputs, int cbSize);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DISPLAY_DEVICE
    {
        public int cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
        public int StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public short dmSpecVersion;
        public short dmDriverVersion;
        public short dmSize;
        public short dmDriverExtra;
        public int dmFields;
        public int dmPositionX;
        public int dmPositionY;
        public int dmDisplayOrientation;
        public int dmDisplayFixedOutput;
        public short dmColor;
        public short dmDuplex;
        public short dmYResolution;
        public short dmTTOption;
        public short dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel;
        public int dmPelsWidth;
        public int dmPelsHeight;
        public int dmDisplayFlags;
        public int dmDisplayFrequency;
        public int dmICMMethod;
        public int dmICMIntent;
        public int dmMediaType;
        public int dmDitherType;
        public int dmReserved1;
        public int dmReserved2;
        public int dmPanningWidth;
        public int dmPanningHeight;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public int type;
        public MOUSEINPUT mi;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }
}
