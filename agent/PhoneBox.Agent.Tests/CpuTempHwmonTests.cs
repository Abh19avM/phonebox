using PhoneBox.Agent;
using Xunit;

/// <summary>
/// One Linux hwmon directory: the package sensor when the driver has temp1_input, otherwise the hottest core.
/// Older Intel Xeons (coretemp without "Package id") report only per-core temperatures, so the phone showed no CPU
/// temperature at all.
/// </summary>
public sealed class CpuTempHwmonTests
{
    private static string Sensor(params (string File, string Text)[] files)
    {
        var dir = Directory.CreateTempSubdirectory("pb-hwmon-").FullName;
        foreach (var (file, text) in files) File.WriteAllText(Path.Combine(dir, file), text + "\n");
        return dir;
    }

    [Fact]
    public void APackageSensorWinsOverTheCores()
    {
        var dir = Sensor(("temp1_input", "52000"), ("temp2_input", "61000"));
        Assert.Equal(52.0, UnixSystem.ReadHwmonTemp(dir));
    }

    [Fact]
    public void AProcessorWithoutAPackageSensorUsesItsHottestCore()
    {
        // Old Xeons expose no package id: coretemp starts at temp2_input, labelled "Core N".
        var dir = Sensor(("temp2_input", "43000"), ("temp3_input", "37000"), ("temp4_input", "47000"));
        Assert.Equal(47.0, UnixSystem.ReadHwmonTemp(dir));
    }

    [Fact]
    public void AMalformedPackageSensorFallsBackToTheCores()
    {
        var dir = Sensor(("temp1_input", "n/a"), ("temp2_input", "39000"));
        Assert.Equal(39.0, UnixSystem.ReadHwmonTemp(dir));
    }

    [Fact]
    public void NoReadableTemperatureIsNull()
    {
        var dir = Sensor(("name", "coretemp"));
        Assert.Null(UnixSystem.ReadHwmonTemp(dir));
    }

    [Fact]
    public void AFolderThatIsGoneIsNullNotAnException()
    {
        Assert.Null(UnixSystem.ReadHwmonTemp(Path.Combine(Path.GetTempPath(), "pb-hwmon-missing-" + Guid.NewGuid())));
    }
}
