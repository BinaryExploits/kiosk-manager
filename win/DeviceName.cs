using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace EasyDKiosk;

/// <summary>Builds and persists EasyDisplay-Category-NN TV names for the wizard.</summary>
public static class DeviceName
{
    public const string Prefix = "EasyDisplay";
    public const int MaxCategoryLength = 20;
    public const int MaxNumber = 99;
    public static readonly string[] SuggestedCategories = { "Entrance", "Counter", "Window", "Menu", "Promo" };

    private static readonly Regex TrailingNumber = new(@"-\d+$");
    private static readonly Regex FullNameRx = new(@"^EasyDisplay-[A-Za-z0-9](?:[A-Za-z0-9-]{0,18}[A-Za-z0-9])?-[0-9]{2,}$");

    public static string DefaultStorePath
    {
        get
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EasyDKiosk");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, "device-names.json");
        }
    }

    /// <summary>Letters, numbers and hyphens only, no spaces, at most 20 characters.</summary>
    public static string SanitizeCategory(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        var t = raw.Trim();
        // If the shopkeeper pastes a full name, drop the prefix and the trailing number only then.
        if (t.StartsWith(Prefix + "-", StringComparison.OrdinalIgnoreCase))
        {
            t = t.Substring(Prefix.Length + 1);
            t = TrailingNumber.Replace(t, "");
        }

        var sb = new StringBuilder();
        foreach (var c in t)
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
        if (s.Length > MaxCategoryLength)
        {
            s = s.Substring(0, MaxCategoryLength);
            while (s.EndsWith("-", StringComparison.Ordinal)) s = s.Substring(0, s.Length - 1);
        }
        return s;
    }

    public static bool HasValidCategory(string raw) => SanitizeCategory(raw).Length > 0;

    public static string Format(string category, int number)
    {
        var cat = SanitizeCategory(category);
        if (cat.Length == 0) return "";
        if (number < 1) number = 1;
        return Prefix + "-" + cat + "-" + number.ToString("00");
    }

    public static bool IsValidFullName(string name) => !string.IsNullOrEmpty(name) && FullNameRx.IsMatch(name);

    public static bool TryParseNumber(string name, out string category, out int number)
    {
        category = "";
        number = 0;
        if (string.IsNullOrEmpty(name) || !name.StartsWith(Prefix + "-", StringComparison.Ordinal)) return false;
        var rest = name.Substring(Prefix.Length + 1);
        var dash = rest.LastIndexOf('-');
        if (dash <= 0 || dash == rest.Length - 1) return false;
        if (!int.TryParse(rest.Substring(dash + 1), out number) || number < 1) return false;
        category = SanitizeCategory(rest.Substring(0, dash));
        return category.Length > 0;
    }
}

public sealed class DeviceNameStore
{
    public string LastCategory { get; set; } = "Entrance";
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
                    store.LastCategory = DeviceName.HasValidCategory(loaded.LastCategory)
                        ? DeviceName.SanitizeCategory(loaded.LastCategory)
                        : "Entrance";
                    if (loaded.Counters != null)
                    {
                        foreach (var kv in loaded.Counters)
                        {
                            var key = DeviceName.SanitizeCategory(kv.Key);
                            if (key.Length == 0) continue;
                            int n = kv.Value;
                            if (n < 0) n = 0;
                            if (store.Counters.TryGetValue(key, out var existing))
                                store.Counters[key] = Math.Max(existing, n);
                            else
                                store.Counters[key] = n;
                        }
                    }
                }
            }
        }
        catch
        {
            // Corrupt or unreadable file: start from defaults and overwrite on the next save.
        }
        return store;
    }

    public int PeekNext(string category)
    {
        var key = DeviceName.SanitizeCategory(category);
        if (key.Length == 0) return 1;
        if (!TryGetCounter(key, out var n)) return 1;
        return n >= DeviceName.MaxNumber ? DeviceName.MaxNumber : n + 1;
    }

    public void Record(string category, int number)
    {
        var key = DeviceName.SanitizeCategory(category);
        if (key.Length == 0) return;
        if (number < 1) number = 1;
        LastCategory = key;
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
        // Serialize a copy with an ordinary dictionary so the comparer does not matter.
        var dump = new DeviceNameStore
        {
            LastCategory = LastCategory ?? "Entrance",
            Counters = new Dictionary<string, int>(Counters ?? new Dictionary<string, int>(), StringComparer.Ordinal)
        };
        File.WriteAllText(tmp, JsonSerializer.Serialize(dump, JsonOpts));
        File.Copy(tmp, path, overwrite: true);
        try { File.Delete(tmp); } catch { }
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
