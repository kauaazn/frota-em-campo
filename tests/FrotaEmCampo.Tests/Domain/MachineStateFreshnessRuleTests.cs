using FrotaEmCampo.Domain.Rules;

namespace FrotaEmCampo.Tests.Domain;

public class MachineStateFreshnessRuleTests
{
    private static readonly DateTime BaseTime = new(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void ShouldUpdate_NoCurrentState_ReturnsTrue()
    {
        Assert.True(MachineStateFreshnessRule.ShouldUpdate(null, BaseTime));
    }

    [Fact]
    public void ShouldUpdate_NewReadingNewerThanCurrent_ReturnsTrue()
    {
        Assert.True(MachineStateFreshnessRule.ShouldUpdate(BaseTime, BaseTime.AddMinutes(1)));
    }

    [Fact]
    public void ShouldUpdate_NewReadingOlderThanCurrent_ReturnsFalse()
    {
        Assert.False(MachineStateFreshnessRule.ShouldUpdate(BaseTime, BaseTime.AddMinutes(-1)));
    }

    [Fact]
    public void ShouldUpdate_NewReadingSameAsCurrent_ReturnsFalse()
    {
        Assert.False(MachineStateFreshnessRule.ShouldUpdate(BaseTime, BaseTime));
    }
}
