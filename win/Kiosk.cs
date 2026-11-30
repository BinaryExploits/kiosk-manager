using System.Text;
using System.Text.RegularExpressions;

namespace EasyDKiosk;

public enum StepState { Pending, Running, Done, Failed, Skipped }

public sealed class AppEntry
{
    public string Package = "";
    public string Label = "";
    public bool System;
}

public sealed class HomeCandidate
{
    public string Package = "";
    public string Why = "";
    public bool Recommended;
    public override string ToString() => $"{Package}   — {Why}";
}

/// <summary>All device-side operations for building and removing the kiosk.</summary>
public sealed class KioskOps
{
    public const string DefaultTarget = "com.taknik.easydplayer";
    public const string DefaultTargetName = "Easy Display Player";
    public const string KioskPkg = "com.easyd.kiosk";
    public const string HomeComponent = "com.easyd.kiosk/.HomeAlias";
    public const string ReceiverComponent = "com.easyd.kiosk/.ConfigReceiver";
    public const string DeviceStateFile = "/data/local/tmp/easyd_kiosk_disabled.txt";
    public const string A11yComponent = "com.easyd.kiosk/com.easyd.kiosk.KioskKeyService";
    public const string A11yComponentShort = "com.easyd.kiosk/.KioskKeyService";

    public static readonly string[] KnownStock =
    {
        "com.google.android.tvlauncher",          // Android TV home (Xiaomi Mi TV Stick, etc.)
        "com.google.android.apps.tv.launcherx",   // Google TV home (Chromecast with Google TV)
        "com.google.android.tungsten.setupwraith" // Google TV helper that re-enables its home
    };

    /// <summary>Never disable these, even if they answer the HOME intent (boot / settings / setup).</summary>
    public static readonly HashSet<string> Protected = new(StringComparer.Ordinal)
    {
        "android", "com.android.settings", "com.android.tv.settings", "com.google.android.tv.settings",
        "com.android.provision", "com.google.android.setupwizard", "com.google.android.tv.setupwizard",
        "com.android.systemui", "com.android.shell", KioskPkg
    };

    private static readonly Regex PkgRx = new(@"^[A-Za-z][A-Za-z0-9_]*(\.[A-Za-z0-9_]+)+$");
    private static readonly Regex ComponentRx = new(@"(?<![\w.])([A-Za-z][\w]*(?:\.[\w]+)+)/(\.?[\w.$]+)");

    private readonly Adb _adb;
    private readonly Action<string> _log;
    public KioskOps(Adb adb, Action<string> log) { _adb = adb; _log = log; }

    public static bool ValidPackage(string p) => p != null && PkgRx.IsMatch(p);

    public async Task<bool> IsInstalledAsync(string s, string pkg, bool quiet = true)
    {
        var r = await _adb.ShellAsync(s, $"pm list packages {pkg}", quiet);
        return r.Out.Split('\n').Any(l => l.Trim() == "package:" + pkg);
    }

    public async Task<HashSet<string>> PackagesAsync(string s, string flags)
    {
        var r = await _adb.ShellAsync(s, $"pm list packages {flags}", true);
        return new HashSet<string>(r.Out.Split('\n').Select(l => l.Trim())
            .Where(l => l.StartsWith("package:")).Select(l => l.Substring(8)));
    }

    public async Task<string> PropAsync(string s, string name)
        => (await _adb.ShellAsync(s, $"getprop {name}", true)).Out.Trim();

    public async Task<string> VersionNameAsync(string s, string pkg)
    {
        var r = await _adb.ShellAsync(s, $"dumpsys package {pkg}", true);
        var m = Regex.Match(r.Out, @"versionName=(\S+)");
        return m.Success && m.Groups[1].Value != "null" ? m.Groups[1].Value : "";
    }

    /// <summary>Packages whose activities currently answer MAIN/HOME (enabled ones only).</summary>
    public async Task<List<(string Pkg, string Component)>> HomeActivitiesAsync(string s, bool quiet = true)
    {
        var r = await _adb.ShellAsync(s,
            "cmd package query-activities --brief --user 0 -a android.intent.action.MAIN -c android.intent.category.HOME", quiet);
        var list = new List<(string, string)>();
        foreach (Match m in ComponentRx.Matches(r.Out))
        {
            var pkg = m.Groups[1].Value;
            if (!list.Any(x => x.Item2 == m.Value)) list.Add((pkg, m.Value));
        }
        return list;
    }

    public async Task<string> ResolveHomeAsync(string s)
    {
        var r = await _adb.ShellAsync(s,
            "cmd package resolve-activity --brief --user 0 -a android.intent.action.MAIN -c android.intent.category.HOME");
        var last = r.Out.Split('\n').Select(l => l.Trim()).LastOrDefault(l => l.Length > 0) ?? "";
        return last;
    }

    /// <summary>Home screens that should be turned off so only the kiosk is left.</summary>
    public async Task<List<HomeCandidate>> CandidatesToDisableAsync(string s, string target)
    {
        var enabled = await PackagesAsync(s, "-e");
        var res = new List<HomeCandidate>();
        foreach (var k in KnownStock)
            if (enabled.Contains(k))
                res.Add(new HomeCandidate { Package = k, Recommended = true,
                    Why = k.EndsWith("setupwraith") ? "Google TV helper (would switch Google TV home back on)" : "stock home screen with suggestions" });
        foreach (var (pkg, comp) in await HomeActivitiesAsync(s))
        {
            if (pkg == target || Protected.Contains(pkg) || res.Any(c => c.Package == pkg)) continue;
            if (comp.Contains("FallbackHome", StringComparison.OrdinalIgnoreCase)) continue;
            var lower = pkg.ToLowerInvariant();
            bool risky = lower.Contains("setting") || lower.Contains("setup") || lower.Contains("provision");
            if (risky) continue;
            res.Add(new HomeCandidate { Package = pkg, Recommended = true, Why = "other home screen / launcher" });
        }
        return res;
    }

    public async Task<(int Code, string Data)> BroadcastAsync(string s, string action, string extras = "")
    {
        var r = await _adb.ShellAsync(s,
            $"am broadcast --include-stopped-packages -n {ReceiverComponent} -a {action} {extras}".Trim(), true, 120000);
        var m = Regex.Match(r.Out, @"Broadcast completed: result=(-?\d+)(?:, data=""(?<d>[^""]*)"")?");
        if (!m.Success) { _log("  broadcast reply: " + r.All); return (int.MinValue, ""); }
        return (int.Parse(m.Groups[1].Value), m.Groups["d"].Value);
    }

    public async Task<bool> InstallKioskAsync(string s)
    {
        var apk = Adb.ExtractApk();
        var r = await _adb.RunAsync(180000, false, "-s", s, "install", "-r", apk);
        return r.Out.Contains("Success");
    }

    /// <summary>Launchable apps with labels, via the kiosk helper (installed if needed); falls back to package names.</summary>
    public async Task<List<AppEntry>> ListAppsAsync(string s)
    {
        if (!await IsInstalledAsync(s, KioskPkg))
        {
            _log("Installing the kiosk helper to read app names (this does not change the home screen yet)...");
            await InstallKioskAsync(s);
        }
        var (code, data) = await BroadcastAsync(s, "com.easyd.kiosk.LIST_APPS");
        var apps = new List<AppEntry>();
        if (code == 1 && data.StartsWith("APPS:"))
        {
            try
            {
                var txt = Encoding.UTF8.GetString(Convert.FromBase64String(data.Substring(5)));
                foreach (var line in txt.Split('\n'))
                {
                    var p = line.Split('\t');
                    if (p.Length >= 3 && ValidPackage(p[0]))
                        apps.Add(new AppEntry { Package = p[0], Label = p[1], System = p[2] == "1" });
                }
            }
            catch (Exception ex) { _log("Could not read app names: " + ex.Message); }
        }
        if (apps.Count == 0)
        {
            _log("Falling back to package names (pm list packages -3).");
            foreach (var p in (await PackagesAsync(s, "-3")).OrderBy(x => x))
                if (p != KioskPkg) apps.Add(new AppEntry { Package = p, Label = p });
        }
        return apps.OrderBy(a => a.Label, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static string LocalStatePath(string deviceId)
        => Path.Combine(Adb.DataDir, "disabled-" + Regex.Replace(deviceId, @"[^\w.-]", "_") + ".txt");

    public async Task SaveStateAsync(string s, string deviceId, IEnumerable<string> pkgs)
    {
        var list = pkgs.Where(ValidPackage).Distinct().ToList();
        try { await File.WriteAllLinesAsync(LocalStatePath(deviceId), list); } catch (Exception ex) { _log("Could not save local state: " + ex.Message); }
        await _adb.ShellAsync(s, $"echo '{string.Join(" ", list)}' > {DeviceStateFile}", true);
    }

    public async Task<HashSet<string>> LoadStateAsync(string s, string deviceId)
    {
        var set = new HashSet<string>();
        var f = LocalStatePath(deviceId);
        if (File.Exists(f)) foreach (var l in await File.ReadAllLinesAsync(f)) if (ValidPackage(l.Trim())) set.Add(l.Trim());
        var r = await _adb.ShellAsync(s, $"cat {DeviceStateFile}", true);
        if (r.Ok) foreach (var p in r.Out.Split(new[] { ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries)) if (ValidPackage(p)) set.Add(p);
        return set;
    }

    public async Task ClearStateAsync(string s, string deviceId)
    {
        try { File.Delete(LocalStatePath(deviceId)); } catch { }
        await _adb.ShellAsync(s, $"rm -f {DeviceStateFile}", true);
    }

    static bool IsOurA11y(string c)
        => c == A11yComponent || c == A11yComponentShort
           || c.Equals(A11yComponent, StringComparison.OrdinalIgnoreCase)
           || c.Equals(A11yComponentShort, StringComparison.OrdinalIgnoreCase);

    static List<string> SplitA11y(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || raw.Trim() == "null") return new List<string>();
        return raw.Split(':').Select(x => x.Trim()).Where(x => x.Length > 0 && x != "null").ToList();
    }

    public async Task<string> GetEnabledA11yAsync(string s)
        => (await _adb.ShellAsync(s, "settings get secure enabled_accessibility_services", true)).Out.Trim();

    /// <summary>Append our key-service to enabled_accessibility_services and turn accessibility on. Does not overwrite other services.</summary>
    public async Task<bool> EnableMenuShortcutAsync(string s)
    {
        var parts = SplitA11y(await GetEnabledA11yAsync(s));
        if (!parts.Any(IsOurA11y)) parts.Add(A11yComponent);
        var joined = string.Join(":", parts);
        await _adb.ShellAsync(s, "settings put secure enabled_accessibility_services " + joined);
        await _adb.ShellAsync(s, "settings put secure accessibility_enabled 1");
        var after = SplitA11y(await GetEnabledA11yAsync(s));
        bool ok = after.Any(IsOurA11y);
        _log(ok ? "Kiosk menu shortcut enabled." : "Could not enable the kiosk menu shortcut.");
        return ok;
    }

    /// <summary>Remove only our key-service from enabled_accessibility_services. Leaves other services and accessibility_enabled alone.</summary>
    public async Task<bool> DisableMenuShortcutAsync(string s)
    {
        var parts = SplitA11y(await GetEnabledA11yAsync(s));
        var kept = parts.Where(c => !IsOurA11y(c)).ToList();
        await _adb.ShellAsync(s, "settings put secure enabled_accessibility_services " + (kept.Count == 0 ? "''" : string.Join(":", kept)));
        var after = SplitA11y(await GetEnabledA11yAsync(s));
        bool ok = !after.Any(IsOurA11y);
        _log(ok ? "Kiosk menu shortcut removed." : "Could not remove the kiosk menu shortcut from accessibility settings.");
        return ok;
    }

    public async Task<(string DeviceName, string BluetoothName)> GetFriendlyNameAsync(string s)
    {
        var dev = CleanSetting((await _adb.ShellAsync(s, "settings get global device_name", true, 8000)).Out);
        var bt = CleanSetting((await _adb.ShellAsync(s, "settings get secure bluetooth_name", true, 8000)).Out);
        return (dev, bt);
    }

    static string CleanSetting(string raw)
    {
        var t = (raw ?? "").Trim();
        if (t.Length == 0 || t == "null") return "";
        return t;
    }

    static bool NamesMatch(string actual, string wanted)
        => string.Equals((actual ?? "").Trim(), wanted, StringComparison.Ordinal);

    static bool LooksUnavailable(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        var t = text.ToLowerInvariant();
        return t.Contains("can't find service") || t.Contains("cannot find service")
            || t.Contains("unknown command") || t.Contains("not found")
            || t.Contains("no shell command") || t.Contains("does not exist")
            || t.Contains("unavailable");
    }

    /// <summary>Sets settings global device_name and, where possible, the Bluetooth name. Soft-fails: never throws for a rejected name.</summary>
    public async Task<DeviceNameApplyResult> SetFriendlyNameAsync(string s, string name)
    {
        var result = new DeviceNameApplyResult { Requested = name ?? "" };
        if (!DeviceName.IsValidFullName(name))
        {
            result.Note = "That name is not valid.";
            return result;
        }

        try
        {
            var before = await GetFriendlyNameAsync(s);
            _log("Current TV name: " + (before.DeviceName.Length > 0 ? before.DeviceName : "(none)")
                + "  ·  Bluetooth: " + (before.BluetoothName.Length > 0 ? before.BluetoothName : "(none)"));

            await _adb.ShellAsync(s, "settings put global device_name " + name, false, 8000);
            await _adb.ShellAsync(s, "settings put secure bluetooth_name " + name, false, 8000);

            // On newer builds, also try the bluetooth manager shell if it is present.
            try
            {
                var help = await _adb.ShellAsync(s, "cmd bluetooth_manager", true, 8000);
                var text = help.All ?? "";
                if (!LooksUnavailable(text))
                {
                    string[] cmds;
                    if (Regex.IsMatch(text, @"\bset-name\b", RegexOptions.IgnoreCase))
                        cmds = new[] { "cmd bluetooth_manager set-name " + name };
                    else if (Regex.IsMatch(text, @"\bsetName\b"))
                        cmds = new[] { "cmd bluetooth_manager setName " + name };
                    else if (Regex.IsMatch(text, @"\brename\b", RegexOptions.IgnoreCase))
                        cmds = new[] { "cmd bluetooth_manager rename " + name };
                    else
                        cmds = new[] { "cmd bluetooth_manager set-name " + name, "cmd bluetooth set-name " + name };
                    foreach (var cmd in cmds)
                    {
                        var r = await _adb.ShellAsync(s, cmd, true, 8000);
                        if (LooksUnavailable(r.All)) continue;
                        if (r.Ok) break;
                    }
                }
            }
            catch (Exception ex) { _log("bluetooth_manager: " + ex.Message); }

            var after = await GetFriendlyNameAsync(s);
            result.DeviceName = after.DeviceName;
            result.BluetoothName = after.BluetoothName;
            result.DeviceNameOk = NamesMatch(after.DeviceName, name);
            result.BluetoothOk = NamesMatch(after.BluetoothName, name);
            if (!result.DeviceNameOk)
            {
                result.Note = "This TV did not accept the new name (the build may not allow renaming over ADB). The kiosk was not affected.";
                _log("Name not accepted. Read back device_name=" + (after.DeviceName.Length > 0 ? after.DeviceName : "(empty)")
                    + " bluetooth_name=" + (after.BluetoothName.Length > 0 ? after.BluetoothName : "(empty)"));
            }
            else if (!result.BluetoothOk)
            {
                result.Note = "The TV name was set, but the Bluetooth name could not be changed.";
                _log("device_name is " + after.DeviceName + ", but bluetooth_name is "
                    + (after.BluetoothName.Length > 0 ? after.BluetoothName : "(empty)") + ".");
            }
            else
                _log("TV name set to " + after.DeviceName + ".");
        }
        catch (Exception ex)
        {
            result.Note = "The TV name could not be set: " + ex.Message;
            _log("SetFriendlyName: " + ex.Message);
        }
        return result;
    }

    /// <summary>
    /// When <paramref name="enableAutoOff"/> is false (kiosk setup), turning the TV off over HDMI-CEC
    /// should not put the stick to sleep. When true (restore), the default auto-off behaviour is put back.
    /// Soft-fails: never throws if the build rejects the setting.
    /// </summary>
    public async Task<KioskPowerResult> SetHdmiAutoDeviceOffAsync(string s, bool enableAutoOff)
    {
        var want = enableAutoOff ? KioskPower.RestoreValue : KioskPower.ApplyValue;
        var result = new KioskPowerResult();
        try
        {
            var before = KioskPower.Normalize((await _adb.ShellAsync(s, KioskPower.GetCommand(), true, 8000)).Out);
            _log("hdmi_control_auto_device_off_enabled was " + (before.Length > 0 ? before : "(unset)") + ".");
            await _adb.ShellAsync(s, KioskPower.PutCommand(want), false, 8000);
            var after = KioskPower.Normalize((await _adb.ShellAsync(s, KioskPower.GetCommand(), true, 8000)).Out);
            result.Value = after;
            result.Ok = after == want;
            if (result.Ok)
            {
                result.Note = enableAutoOff
                    ? "HDMI auto-off is back on, so the stick may sleep when the TV is turned off."
                    : "The stick is set to stay on when the TV is turned off.";
                _log(result.Note);
            }
            else
            {
                result.Note = enableAutoOff
                    ? "Could not restore HDMI auto-off (the stick may stay on when the TV is turned off)."
                    : "This TV did not accept the HDMI setting, so turning the TV off may still put the stick to sleep.";
                _log(result.Note + " Read back: " + (after.Length > 0 ? after : "(empty)"));
            }
        }
        catch (Exception ex)
        {
            result.Ok = false;
            result.Note = (enableAutoOff ? "Could not restore HDMI auto-off: " : "Could not set the HDMI sleep setting: ") + ex.Message;
            _log(result.Note);
        }
        return result;
    }
}
