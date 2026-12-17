namespace PhoneBox.Agent;

/// <summary>Desktop coordinates and size of the active virtual extended monitor.</summary>
public sealed record DisplayBounds(int X, int Y, int Width, int Height, string? DeviceName = null);

/// <summary>Result of probing the host OS for virtual extended display support.</summary>
public sealed record VirtualDisplayProbe(
    bool Supported,
    bool DriverInstalled,
    string Backend,
    string? DriverName = null,
    string? InstallHint = null);

/// <summary>Normalized (0..1) pointer/touch event sent from the phone to the virtual display.</summary>
public sealed record MonitorInputEvent(string Type, double X, double Y, int Button = 0, int DeltaY = 0);

/// <summary>Platform-specific virtual extended display lifecycle, capture args, and input injection.</summary>
public interface IVirtualDisplayBackend
{
    VirtualDisplayProbe Probe();
    Task<(DisplayBounds? Bounds, string? Error)> AttachAsync(int width, int height, int fps, CancellationToken ct);
    Task DetachAsync(CancellationToken ct);
    void InjectInput(DisplayBounds bounds, MonitorInputEvent input);
    string[] BuildFfmpegArgs(DisplayBounds bounds, MonitorConfig cfg);
}

/// <summary>
/// Extracts Annex-B H.264 NAL units from an ffmpeg stdout byte stream and remembers the latest
/// SPS (7) / PPS (8) parameter sets so newly connected clients can initialize MediaCodec immediately.
/// </summary>
internal sealed class H264NalBuffer
{
    private readonly List<byte> _buf = new(65536);
    private byte[]? _sps;
    private byte[]? _pps;

    public byte[]? Sps => _sps;
    public byte[]? Pps => _pps;

    /// <summary>Appends incoming Annex-B bytes and returns complete NAL units (each including its 4-byte start code).</summary>
    public List<byte[]> Push(ReadOnlySpan<byte> chunk)
    {
        var units = new List<byte[]>();
        _buf.AddRange(chunk);

        var span = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_buf);
        var start = FindStartCode(span, 0, out var startLen);
        if (start < 0)
        {
            if (_buf.Count > 4) _buf.RemoveRange(0, _buf.Count - 4);
            return units;
        }

        var pos = start;
        while (true)
        {
            var next = FindStartCode(span, pos + startLen, out var nextLen);
            if (next < 0) break;

            var nalStart = pos + startLen;
            var nalLen = next - nalStart;
            if (nalLen > 0)
            {
                var framed = new byte[4 + nalLen];
                framed[3] = 1;
                span.Slice(nalStart, nalLen).CopyTo(framed.AsSpan(4));
                RememberParameterSet(framed);
                units.Add(framed);
            }

            pos = next;
            startLen = nextLen;
        }

        if (pos > 0) _buf.RemoveRange(0, pos);
        return units;
    }

    public void Reset()
    {
        _buf.Clear();
        _sps = null;
        _pps = null;
    }

    private void RememberParameterSet(byte[] framedNal)
    {
        if (framedNal.Length <= 4) return;
        var nalType = framedNal[4] & 0x1F;
        if (nalType == 7) _sps = framedNal;
        else if (nalType == 8) _pps = framedNal;
    }

    internal static int FindStartCode(ReadOnlySpan<byte> data, int offset, out int length)
    {
        for (var i = offset; i <= data.Length - 3; i++)
        {
            if (data[i] == 0 && data[i + 1] == 0)
            {
                if (data[i + 2] == 1)
                {
                    length = 3;
                    return i;
                }
                if (i <= data.Length - 4 && data[i + 2] == 0 && data[i + 3] == 1)
                {
                    length = 4;
                    return i;
                }
            }
        }
        length = 0;
        return -1;
    }
}
