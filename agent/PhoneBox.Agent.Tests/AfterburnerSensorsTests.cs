using System.Buffers.Binary;
using System.Text;
using PhoneBox.Agent;
using Xunit;

/// <summary>
/// MSI Afterburner's monitoring shared memory (MAHM v2.0): the CPU temperature is the hottest temperature entry and the
/// power is the whole-CPU entry, so a per-core power reading never stands in for the package.
/// </summary>
public sealed class AfterburnerSensorsTests
{
    private const int Header = 32;
    private const int EntrySize = AfterburnerSensors.MinEntrySize;

    private sealed record Entry(string Name, float Value, uint Src, uint Gpu = AfterburnerSensors.WholeCpu);

    private static byte[] Memory(params Entry[] entries) => Memory(AfterburnerSensors.Signature, 0x00020000, entries);

    private static byte[] Memory(uint signature, uint version, params Entry[] entries)
    {
        var mem = new byte[Header + entries.Length * EntrySize];
        BinaryPrimitives.WriteUInt32LittleEndian(mem.AsSpan(0), signature);
        BinaryPrimitives.WriteUInt32LittleEndian(mem.AsSpan(4), version);
        BinaryPrimitives.WriteUInt32LittleEndian(mem.AsSpan(8), Header);
        BinaryPrimitives.WriteUInt32LittleEndian(mem.AsSpan(12), (uint)entries.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(mem.AsSpan(16), EntrySize);
        for (var i = 0; i < entries.Length; i++)
        {
            var o = Header + i * EntrySize;
            Encoding.ASCII.GetBytes(entries[i].Name).CopyTo(mem, o);
            var data = o + AfterburnerSensors.DataOffset;
            BinaryPrimitives.WriteSingleLittleEndian(mem.AsSpan(data), entries[i].Value);
            BinaryPrimitives.WriteUInt32LittleEndian(mem.AsSpan(data + 16), entries[i].Gpu);
            BinaryPrimitives.WriteUInt32LittleEndian(mem.AsSpan(data + 20), entries[i].Src);
        }
        return mem;
    }

    [Fact]
    public void TheHottestCoreIsTheCpuTemperatureAndTheWholeCpuEntryThePower()
    {
        var mem = Memory(
            new Entry("GPU temperature", 43f, 0x00, Gpu: 0),
            new Entry("CPU9 temperature", 68.5f, AfterburnerSensors.SrcCpuTemp, Gpu: 8),
            new Entry("CPU10 temperature", 69.6f, AfterburnerSensors.SrcCpuTemp, Gpu: 9),
            new Entry("CPU1 power", 10.6f, AfterburnerSensors.SrcCpuPower, Gpu: 0),
            new Entry("CPU power", 107.2f, AfterburnerSensors.SrcCpuPower));
        Assert.Equal(((double?)69.6, (double?)107.2), AfterburnerSensors.Parse(mem));
    }

    [Fact]
    public void PerCorePowerAloneIsNoPackagePower()
    {
        var mem = Memory(
            new Entry("CPU temperature", 55f, AfterburnerSensors.SrcCpuTemp),
            new Entry("CPU1 power", 10.6f, AfterburnerSensors.SrcCpuPower, Gpu: 0));
        Assert.Equal(((double?)55.0, (double?)null), AfterburnerSensors.Parse(mem));
    }

    [Fact]
    public void EntriesWithoutDataAreSkipped()
    {
        // Afterburner writes FLT_MAX into a source it cannot read
        var mem = Memory(
            new Entry("CPU1 temperature", float.MaxValue, AfterburnerSensors.SrcCpuTemp, Gpu: 0),
            new Entry("CPU power", float.NaN, AfterburnerSensors.SrcCpuPower));
        Assert.Equal(((double?)null, (double?)null), AfterburnerSensors.Parse(mem));
    }

    [Theory]
    [InlineData(0xDEADu, 0x00020000u)]      // Afterburner is shutting down
    [InlineData(AfterburnerSensors.Signature, 0x00010000u)] // the older v1 layout
    [InlineData(AfterburnerSensors.Signature, 0x00030000u)] // a future major version may move the fields
    public void AnUnknownOrClosingMemoryGivesNothing(uint signature, uint version)
    {
        var mem = Memory(signature, version, new Entry("CPU temperature", 55f, AfterburnerSensors.SrcCpuTemp));
        Assert.Equal(((double?)null, (double?)null), AfterburnerSensors.Parse(mem));
    }

    [Fact]
    public void AMinorVersionOfTheSameLayoutIsRead()
    {
        var mem = Memory(AfterburnerSensors.Signature, 0x00020001, new Entry("CPU temperature", 55f, AfterburnerSensors.SrcCpuTemp));
        Assert.Equal(((double?)55.0, (double?)null), AfterburnerSensors.Parse(mem));
    }

    [Fact]
    public void AHeaderThatPromisesMoreEntriesThanThereAreGivesNothing()
    {
        var mem = Memory(new Entry("CPU temperature", 55f, AfterburnerSensors.SrcCpuTemp));
        BinaryPrimitives.WriteUInt32LittleEndian(mem.AsSpan(12), 2);
        Assert.Equal(((double?)null, (double?)null), AfterburnerSensors.Parse(mem));
        Assert.Equal(((double?)null, (double?)null), AfterburnerSensors.Parse(mem.AsSpan(0, 16)));
    }

    [Fact]
    public void TheHeaderAloneTellsHowMuchToRead()
    {
        var mem = Memory(
            new Entry("CPU temperature", 55f, AfterburnerSensors.SrcCpuTemp),
            new Entry("CPU power", 80f, AfterburnerSensors.SrcCpuPower));
        Assert.Equal(mem.Length, AfterburnerSensors.Length(mem.AsSpan(0, AfterburnerSensors.HeaderLength)));
        Assert.Null(AfterburnerSensors.Length(mem.AsSpan(0, AfterburnerSensors.HeaderLength - 1)));
    }

    [Theory]
    [InlineData(12, 1025u)]                                // more entries than any Afterburner has (1024)
    [InlineData(16, 100u)]                                 // entries too small for the data fields
    [InlineData(16, 1024u * 1024)]                         // or absurdly large
    [InlineData(8, 16u)]                                   // a header smaller than v2.0's
    public void AnImplausibleHeaderAsksForNothing(int field, uint value)
    {
        var mem = Memory(new Entry("CPU temperature", 55f, AfterburnerSensors.SrcCpuTemp));
        BinaryPrimitives.WriteUInt32LittleEndian(mem.AsSpan(field), value);
        Assert.Null(AfterburnerSensors.Length(mem));
        Assert.Equal(((double?)null, (double?)null), AfterburnerSensors.Parse(mem));
    }
}
