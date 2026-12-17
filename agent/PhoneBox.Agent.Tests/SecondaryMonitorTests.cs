using Microsoft.AspNetCore.Http;
using PhoneBox.Agent;
using Xunit;

namespace PhoneBox.Agent.Tests;

public class SecondaryMonitorTests
{
    [Fact]
    public void MonitorConfigNormalizesToEvenH264DimensionsAndValidBounds()
    {
        var cfg = new MonitorConfig
        {
            Width = 1921,
            Height = 1079,
            Fps = 120,
            BitrateMbps = 100
        };
        cfg.Normalize();

        Assert.Equal(1920, cfg.Width);
        Assert.Equal(1078, cfg.Height);
        Assert.Equal(MonitorConfig.MaxFps, cfg.Fps);
        Assert.Equal(MonitorConfig.MaxBitrateMbps, cfg.BitrateMbps);
    }

    [Fact]
    public void H264NalBufferExtractsNalUnitsAndCachesSpsAndPps()
    {
        var buf = new H264NalBuffer();
        // SPS (nal type 7), PPS (nal type 8), IDR (nal type 5)
        byte[] stream =
        [
            0x00, 0x00, 0x00, 0x01, 0x67, 0x42, 0x00, 0x1E,
            0x00, 0x00, 0x01, 0x68, 0xCE, 0x38, 0x80,
            0x00, 0x00, 0x00, 0x01, 0x65, 0x88, 0x84,
            0x00, 0x00, 0x00, 0x01
        ];

        var firstHalf = buf.Push(stream.AsSpan(0, 10));
        var secondHalf = buf.Push(stream.AsSpan(10));
        var all = firstHalf.Concat(secondHalf).ToList();

        Assert.Equal(3, all.Count);
        Assert.NotNull(buf.Sps);
        Assert.NotNull(buf.Pps);
        Assert.Equal(7, buf.Sps![4] & 0x1F);
        Assert.Equal(8, buf.Pps![4] & 0x1F);
        Assert.Equal(5, all[2][4] & 0x1F);
    }

    [Fact]
    public void LinuxXrandrParserFindsPrimaryAndVirtualOutputs()
    {
        const string sample = """
            Screen 0: minimum 320 x 200, current 1920 x 1080, maximum 16384 x 16384
            eDP-1 connected primary 1920x1080+0+0 (normal left inverted right x axis y axis) 309mm x 174mm
            HDMI-1 disconnected (normal left inverted right x axis y axis)
            VIRTUAL1 disconnected (normal left inverted right x axis y axis)
            """;

        var outputs = LinuxVirtualDisplay.ParseXrandrOutputs(sample);
        Assert.Equal(3, outputs.Count);
        Assert.True(outputs[0].Primary);
        Assert.Equal(1920, outputs[0].Width);
        Assert.Equal("VIRTUAL1", LinuxVirtualDisplay.PickVirtualOrDisconnectedOutput(outputs));
    }

    [Fact]
    public void LinuxCvtModelineParserExtractsModeNameAndParams()
    {
        const string cvt = """
            # 1920x1080 59.96 Hz (CVT 2.07M9) hsync: 67.16 kHz; pclk: 173.00 MHz
            Modeline "1920x1080_60.00"  173.00  1920 2048 2248 2576  1080 1083 1088 1120 -hsync +vsync
            """;

        var parsed = LinuxVirtualDisplay.ParseCvtModeline(cvt);
        Assert.NotNull(parsed);
        Assert.Equal("1920x1080_60.00", parsed!.Value.ModeName);
        Assert.StartsWith("173.00", parsed.Value.Params);
    }

    [Fact]
    public void WindowsVirtualAdapterDetectionMatchesKnownIddDrivers()
    {
        Assert.True(WindowsVirtualDisplay.IsKnownVirtualAdapterName("Virtual Display Driver (MttVDD)"));
        Assert.True(WindowsVirtualDisplay.IsKnownVirtualAdapterName("IddSampleDriver"));
        Assert.False(WindowsVirtualDisplay.IsKnownVirtualAdapterName("NVIDIA GeForce RTX 4070"));
    }

    [Fact]
    public void LanAllowListPermitsMonitorStreamAndStatusButNotLocalToggle()
    {
        Assert.True(Lan.AllowedOverLan(new PathString("/api/monitor/status")));
        Assert.True(Lan.AllowedOverLan(new PathString("/api/monitor/stream")));
        Assert.False(Lan.AllowedOverLan(new PathString("/api/monitor/toggle")));
        Assert.False(Lan.AllowedOverLan(new PathString("/api/monitor/settings")));
    }
}
