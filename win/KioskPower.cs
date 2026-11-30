namespace EasyDKiosk;

/// <summary>
/// Android settings used so a kiosk stick stays awake when the TV is turned off over HDMI-CEC,
/// and the matching restore values.
/// </summary>
public static class KioskPower
{
    public const string HdmiAutoDeviceOffKey = "hdmi_control_auto_device_off_enabled";
    public const string Namespace = "global";
    /// <summary>0 = do not put the stick to sleep when the TV is turned off.</summary>
    public const string ApplyValue = "0";
    /// <summary>1 = default: the stick may sleep when the TV is turned off over HDMI-CEC.</summary>
    public const string RestoreValue = "1";

    public static string PutCommand(string value)
        => "settings put " + Namespace + " " + HdmiAutoDeviceOffKey + " " + value;

    public static string GetCommand()
        => "settings get " + Namespace + " " + HdmiAutoDeviceOffKey;

    public static string ApplyCommand => PutCommand(ApplyValue);
    public static string RestoreCommand => PutCommand(RestoreValue);

    public static string Normalize(string raw)
    {
        var t = (raw ?? "").Trim();
        if (t.Length == 0 || string.Equals(t, "null", StringComparison.OrdinalIgnoreCase)) return "";
        return t;
    }

    public static bool IsApplied(string raw) => Normalize(raw) == ApplyValue;
    public static bool IsRestored(string raw) => Normalize(raw) == RestoreValue;
}

public sealed class KioskPowerResult
{
    public bool Ok;
    public string Value = "";
    public string Note = "";
}
