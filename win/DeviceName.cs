using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace EasyDKiosk;

public enum DeviceNameMode
{
    Keep,
    EasyDisplay,
    Custom
}

/// <summary>Builds and persists optional TV names for the wizard: EasyDisplay[-Category]-NN or Custom-NN.</summary>
public static class DeviceName
{
    public const string Prefix = "EasyDisplay";
    public const int MaxCategoryLength = 20;
    public const int MaxCustomBaseLength = 32;
    public const int MaxNumber = 99;
    public static readonly string[] SuggestedCategories = { "Entrance", "Counter", "Window", "Menu", "Promo" };

    private static readonly Regex TrailingNumber = new(@"-\d+$");

    public static int MaxBaseLength => Math.Max(Prefix.Length + 1 + MaxCategoryLength, MaxCustomBaseLength);

    public static string DefaultStorePath
    {
        get
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EasyDKiosk");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, "device-names.json");
        }
    }

    /// <summary>Letters, numbers and hyphens only, no spaces, trimmed and length-limited.</summary>
    public static string SanitizeToken(string raw, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        var sb = new StringBuilder();
        foreach (var c in raw.Trim())
        {
            if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9'))
                sb.Append(c);
            else if (c == '-' || c == ' ' || c == '_')
            {
                if (sb.Length > 0 && sb[sb.Length - 1] != '-') sb.Append('-');
            }
        }
        while (sb.Length > 0 && sb[sb.Length - 1] == '-') sb.Length--;
        var s = sb.ToString();
        if (maxLength > 0 && s.Length > maxLength)
        {
            s = s.Substring(0, maxLength);
            while (s.EndsWith("-", StringComparison.Ordinal)) s = s.Substring(0, s.Length - 1);
        }
        return s;
    }

    /// <summary>Optional category for the Easy Display format. Pasting a full EasyDisplay-… name is unwrapped.</summary>
    public static string SanitizeCategory(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        var t = raw.Trim();
        if (t.Equals(Prefix, StringComparison.OrdinalIgnoreCase)) return "";
        if (t.StartsWith(Prefix + "-", StringComparison.OrdinalIgnoreCase))
        {
            t = t.Substring(Prefix.Length + 1);
            t = TrailingNumber.Replace(t, "");
        }
        return SanitizeToken(t, MaxCategoryLength);
    }

    public static string SanitizeCustomBase(string raw) => SanitizeToken(raw, MaxCustomBaseLength);

    public static bool HasValidCategory(string raw) => SanitizeCategory(raw).Length > 0;

    /// <summary>EasyDisplay-NN, or EasyDisplay-Category-NN when a category is set.</summary>
    public static string Format(string category, int number)
        => FormatEasyDisplay(category, number);

    public static string FormatEasyDisplay(string category, int number)
    {
        var cat = SanitizeCategory(category);
        if (number < 1) number = 1;
        var nn = number.ToString("00");
        return cat.Length == 0 ? Prefix + "-" + nn : Prefix + "-" + cat + "-" + nn;
    }

    public static string FormatCustom(string baseName, int number)
    {
        var b = SanitizeCustomBase(baseName);
        if (b.Length == 0) return "";
        if (number < 1) number = 1;
        return b + "-" + number.ToString("00");
    }

    public static string FormatName(DeviceNameMode mode, string categoryOrCustom, int number)
    {
        if (mode == DeviceNameMode.EasyDisplay) return FormatEasyDisplay(categoryOrCustom, number);
        if (mode == DeviceNameMode.Custom) return FormatCustom(categoryOrCustom, number);
        return "";
    }

    /// <summary>Counter key for the part before -NN: EasyDisplay, EasyDisplay-Entrance, or a custom base.</summary>
    public static string BaseKey(DeviceNameMode mode, string categoryOrCustom)
    {
        if (mode == DeviceNameMode.EasyDisplay)
        {
            var cat = SanitizeCategory(categoryOrCustom);
            return cat.Length == 0 ? Prefix : Prefix + "-" + cat;
        }
        if (mode == DeviceNameMode.Custom) return SanitizeCustomBase(categoryOrCustom);
        return "";
    }

    public static bool IsValidBase(string baseName)
    {
        if (string.IsNullOrEmpty(baseName) || baseName.Length > MaxBaseLength) return false;
        if (baseName[0] == '-' || baseName[baseName.Length - 1] == '-') return false;
        foreach (var c in baseName)
        {
            if (!((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-'))
                return false;
        }
        return true;
    }

    public static bool IsValidFullName(string name)
        => TryParseNumber(name, out var baseName, out var number)
           && string.Equals(baseName + "-" + number.ToString("00"), name, StringComparison.Ordinal);

    public static bool TryParseNumber(string name, out string baseName, out int number)
    {
        baseName = "";
        number = 0;
        if (string.IsNullOrEmpty(name)) return false;
        var dash = name.LastIndexOf('-');
        if (dash <= 0 || dash == name.Length - 1) return false;
        if (!int.TryParse(name.Substring(dash + 1), out number) || number < 1) return false;
        var b = name.Substring(0, dash);
        if (!IsValidBase(b)) return false;
        baseName = b;
        return true;
    }
}

public sealed class DeviceNameStore
{
    public int Version { get; set; }
    public string LastBase { get; set; } = "";
    public string LastCategory { get; set; } = "";
    public Dictionary<string, int> Counters { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    [System.Text.Json.Serialization.JsonIgnore]
    public string PathUsed { get; set; }

    static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public static DeviceNameStore Load(string path = null)
    {
        path ??= DeviceName.DefaultStorePath;
        var store = new DeviceNameStore { PathUsed = path };
        try
        {
            if (File.Exists(path))
            {
                var loaded = JsonSerializer.Deserialize<DeviceNameStore>(File.ReadAllText(path), JsonOpts);
                if (loaded != null)
                {
                    bool migrate = loaded.Version < 2;
                    store.Version = 2;
                    if (loaded.Counters != null)
                    {
                        foreach (var kv in loaded.Counters)
                        {
                            var key = NormalizeStoreKey(kv.Key, migrate);
                            if (key.Length == 0) continue;
                            int n = kv.Value;
                            if (n < 0) n = 0;
                            if (store.Counters.TryGetValue(key, out var existing))
                                store.Counters[key] = Math.Max(existing, n);
                            else
                                store.Counters[key] = n;
                        }
                    }
                    var last = !string.IsNullOrWhiteSpace(loaded.LastBase)
                        ? NormalizeStoreKey(loaded.LastBase, migrate: false)
                        : NormalizeStoreKey(loaded.LastCategory, migrate);
                    store.LastBase = last;
                    store.LastCategory = CategoryFromBase(last);
                }
            }
        }
        catch
        {
            // Corrupt or unreadable file: start from defaults and overwrite on the next save.
        }
        return store;
    }

    public int PeekNext(string baseName)
    {
        var key = NormalizeStoreKey(baseName, migrate: false);
        if (key.Length == 0) return 1;
        if (!TryGetCounter(key, out var n)) return 1;
        return n >= DeviceName.MaxNumber ? DeviceName.MaxNumber : n + 1;
    }

    public void Record(string baseName, int number)
    {
        var key = NormalizeStoreKey(baseName, migrate: false);
        if (key.Length == 0) return;
        if (number < 1) number = 1;
        LastBase = key;
        LastCategory = CategoryFromBase(key);
        int prev = TryGetCounter(key, out var n) ? n : 0;
        UpsertCounter(key, Math.Max(prev, number));
    }

    public void Save(string path = null)
    {
        path ??= PathUsed ?? DeviceName.DefaultStorePath;
        PathUsed = path;
        var dir = System.IO.Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var tmp = path + ".tmp";
        var dump = new DeviceNameStore
        {
            Version = 2,
            LastBase = LastBase ?? "",
            LastCategory = LastCategory ?? "",
            Counters = new Dictionary<string, int>(Counters ?? new Dictionary<string, int>(), StringComparer.Ordinal)
        };
        File.WriteAllText(tmp, JsonSerializer.Serialize(dump, JsonOpts));
        File.Copy(tmp, path, overwrite: true);
        try { File.Delete(tmp); } catch { }
    }

    public static string NormalizeStoreKey(string raw, bool migrate)
    {
        var key = DeviceName.SanitizeToken(raw, DeviceName.MaxBaseLength);
        if (key.Length == 0) return "";
        if (migrate && !key.Equals(DeviceName.Prefix, StringComparison.OrdinalIgnoreCase)
            && !key.StartsWith(DeviceName.Prefix + "-", StringComparison.OrdinalIgnoreCase))
            key = DeviceName.Prefix + "-" + key;
        return key;
    }

    public static string CategoryFromBase(string baseName)
    {
        if (string.IsNullOrEmpty(baseName)) return "";
        if (baseName.Equals(DeviceName.Prefix, StringComparison.OrdinalIgnoreCase)) return "";
        if (baseName.StartsWith(DeviceName.Prefix + "-", StringComparison.OrdinalIgnoreCase))
            return baseName.Substring(DeviceName.Prefix.Length + 1);
        return "";
    }

    bool TryGetCounter(string key, out int value)
    {
        foreach (var kv in Counters)
        {
            if (string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase))
            {
                value = kv.Value;
                return true;
            }
        }
        value = 0;
        return false;
    }

    void UpsertCounter(string key, int value)
    {
        string existing = null;
        foreach (var k in Counters.Keys)
        {
            if (string.Equals(k, key, StringComparison.OrdinalIgnoreCase)) { existing = k; break; }
        }
        if (existing != null && existing != key) Counters.Remove(existing);
        Counters[key] = value;
    }
}

public sealed class DeviceNameApplyResult
{
    public string Requested = "";
    public string DeviceName = "";
    public string BluetoothName = "";
    public bool DeviceNameOk;
    public bool BluetoothOk;
    public string Note = "";
}
