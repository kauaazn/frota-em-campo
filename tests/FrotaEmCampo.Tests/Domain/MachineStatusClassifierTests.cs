using FrotaEmCampo.Domain.Enums;
using FrotaEmCampo.Domain.Rules;

namespace FrotaEmCampo.Tests.Domain;

public class MachineStatusClassifierTests
{
    private readonly MachineStatusClassifier _sut = new(idleRpmThreshold: 800);

    [Fact]
    public void Classify_ZeroRpm_ReturnsOff()
    {
        Assert.Equal(MachineStatus.Off, _sut.Classify(0));
    }

    [Fact]
    public void Classify_NegativeRpm_ReturnsOff()
    {
        Assert.Equal(MachineStatus.Off, _sut.Classify(-10));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(400)]
    [InlineData(800)]
    public void Classify_RpmAtOrBelowThreshold_ReturnsIdle(int rpm)
    {
        Assert.Equal(MachineStatus.Idle, _sut.Classify(rpm));
    }

    [Theory]
    [InlineData(801)]
    [InlineData(1800)]
    public void Classify_RpmAboveThreshold_ReturnsOperating(int rpm)
    {
        Assert.Equal(MachineStatus.Operating, _sut.Classify(rpm));
    }

    [Fact]
    public void Constructor_NegativeThreshold_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MachineStatusClassifier(-1));
    }
}
