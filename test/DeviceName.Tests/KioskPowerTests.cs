using EasyDKiosk;
using Xunit;

namespace EasyDKiosk.Tests;

public class KioskPowerTests
{
    [Fact]
    public void ApplyCommand_DisablesHdmiAutoDeviceOff()
    {
        Assert.Equal("settings put global hdmi_control_auto_device_off_enabled 0", KioskPower.ApplyCommand);
        Assert.Equal("0", KioskPower.ApplyValue);
    }

    [Fact]
    public void RestoreCommand_ReenablesHdmiAutoDeviceOff()
    {
        Assert.Equal("settings put global hdmi_control_auto_device_off_enabled 1", KioskPower.RestoreCommand);
        Assert.Equal("1", KioskPower.RestoreValue);
    }

    [Fact]
    public void GetCommand_ReadsTheSameKey()
    {
        Assert.Equal("settings get global hdmi_control_auto_device_off_enabled", KioskPower.GetCommand());
        Assert.Equal("hdmi_control_auto_device_off_enabled", KioskPower.HdmiAutoDeviceOffKey);
        Assert.Equal(KioskPower.ApplyCommand, KioskPower.PutCommand(KioskPower.ApplyValue));
        Assert.Equal(KioskPower.RestoreCommand, KioskPower.PutCommand(KioskPower.RestoreValue));
    }

    [Theory]
    [InlineData("0", "0")]
    [InlineData(" 0\n", "0")]
    [InlineData("1", "1")]
    [InlineData("  1  ", "1")]
    [InlineData("null", "")]
    [InlineData("NULL", "")]
    [InlineData("", "")]
    [InlineData("   ", "")]
    [InlineData(null, "")]
    public void Normalize_SettingsGetOutput(string raw, string expected)
        => Assert.Equal(expected, KioskPower.Normalize(raw));

    [Theory]
    [InlineData("0", true)]
    [InlineData(" 0 ", true)]
    [InlineData("1", false)]
    [InlineData("null", false)]
    [InlineData("", false)]
    public void IsApplied_TrueOnlyForZero(string raw, bool expected)
        => Assert.Equal(expected, KioskPower.IsApplied(raw));

    [Theory]
    [InlineData("1", true)]
    [InlineData(" 1\n", true)]
    [InlineData("0", false)]
    [InlineData("null", false)]
    [InlineData("", false)]
    public void IsRestored_TrueOnlyForOne(string raw, bool expected)
        => Assert.Equal(expected, KioskPower.IsRestored(raw));
}
