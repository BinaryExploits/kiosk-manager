using EasyDKiosk;
using Xunit;

namespace EasyDKiosk.Tests;

public class DeviceNameTests
{
    [Theory]
    [InlineData("Entrance", "Entrance")]
    [InlineData("Menu Board", "Menu-Board")]
    [InlineData("  hello__world!! ", "hello-world")]
    [InlineData("Kitchen", "Kitchen")]
    [InlineData("Hall-2", "Hall-2")]
    [InlineData("EasyDisplay-Entrance", "Entrance")]
    [InlineData("EasyDisplay-Entrance-01", "Entrance")]
    [InlineData("EasyDisplay", "")]
    [InlineData("Café-1", "Caf-1")]
    [InlineData("---", "")]
    [InlineData("", "")]
    [InlineData("   ", "")]
    [InlineData("Window-Display-Front-Lobby-Extra", "Window-Display-Front")]
    public void SanitizeCategory(string input, string expected)
        => Assert.Equal(expected, DeviceName.SanitizeCategory(input));

    [Theory]
    [InlineData("My Shop", "My-Shop")]
    [InlineData("Shop_TV", "Shop-TV")]
    [InlineData("EasyDisplay", "EasyDisplay")]
    [InlineData("  hello__world!! ", "hello-world")]
    public void SanitizeCustomBase(string input, string expected)
        => Assert.Equal(expected, DeviceName.SanitizeCustomBase(input));

    [Fact]
    public void SanitizeCategory_TruncatesTo20_WithoutTrailingHyphen()
    {
        var s = DeviceName.SanitizeCategory("This-is-a-very-long-category-name");
        Assert.True(s.Length <= 20);
        Assert.False(s.EndsWith("-"));
        Assert.Equal("This-is-a-very-long", s);
    }

    [Fact]
    public void Format_EasyDisplay_CategoryOptional()
    {
        Assert.Equal("EasyDisplay-Entrance-01", DeviceName.Format("Entrance", 1));
        Assert.Equal("EasyDisplay-Menu-Board-12", DeviceName.Format("Menu Board", 12));
        Assert.Equal("EasyDisplay-01", DeviceName.Format("", 1));
        Assert.Equal("EasyDisplay-01", DeviceName.Format("   ", 2 - 1));
        Assert.Equal("EasyDisplay-01", DeviceName.Format("!!!", 1));
        Assert.Equal("EasyDisplay-07", DeviceName.FormatEasyDisplay(null, 7));
        Assert.True(DeviceName.IsValidFullName("EasyDisplay-Entrance-01"));
        Assert.True(DeviceName.IsValidFullName("EasyDisplay-01"));
        Assert.False(DeviceName.IsValidFullName("EasyDisplay"));
        Assert.False(DeviceName.IsValidFullName(""));
    }

    [Fact]
    public void Format_Custom_AppendsNumber()
    {
        Assert.Equal("Shop-TV-01", DeviceName.FormatCustom("Shop TV", 1));
        Assert.Equal("My-Shop-12", DeviceName.FormatName(DeviceNameMode.Custom, "My Shop", 12));
        Assert.Equal("", DeviceName.FormatCustom("!!!", 1));
        Assert.Equal("", DeviceName.FormatName(DeviceNameMode.Keep, "Entrance", 1));
        Assert.True(DeviceName.IsValidFullName("Shop-TV-01"));
        Assert.True(DeviceName.TryParseNumber("EasyDisplay-01", out var base1, out var n1)
            && base1 == "EasyDisplay" && n1 == 1);
        Assert.True(DeviceName.TryParseNumber("EasyDisplay-Entrance-03", out var base2, out var n2)
            && base2 == "EasyDisplay-Entrance" && n2 == 3);
        Assert.True(DeviceName.TryParseNumber("Shop-TV-01", out var base3, out var n3)
            && base3 == "Shop-TV" && n3 == 1);
    }

    [Fact]
    public void BaseKey_DependsOnMode()
    {
        Assert.Equal("EasyDisplay", DeviceName.BaseKey(DeviceNameMode.EasyDisplay, ""));
        Assert.Equal("EasyDisplay-Entrance", DeviceName.BaseKey(DeviceNameMode.EasyDisplay, "Entrance"));
        Assert.Equal("Shop-TV", DeviceName.BaseKey(DeviceNameMode.Custom, "Shop TV"));
        Assert.Equal("", DeviceName.BaseKey(DeviceNameMode.Keep, "Entrance"));
    }

    [Fact]
    public void Store_IncrementsPerBase_AndPersists()
    {
        var path = Path.Combine(Path.GetTempPath(), "easyd-name-test-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var store = DeviceNameStore.Load(path);
            Assert.Equal(1, store.PeekNext("EasyDisplay"));
            store.Record("EasyDisplay", 1);
            store.Save(path);
            Assert.Equal(2, store.PeekNext("EasyDisplay"));
            Assert.Equal(1, store.PeekNext("EasyDisplay-Entrance"));
            Assert.Equal(1, store.PeekNext("Shop-TV"));

            store.Record("EasyDisplay-Entrance", 5);
            store.Record("Shop-TV", 2);
            store.Save(path);
            var loaded = DeviceNameStore.Load(path);
            Assert.Equal("Shop-TV", loaded.LastBase);
            Assert.Equal(2, loaded.PeekNext("EasyDisplay"));
            Assert.Equal(6, loaded.PeekNext("EasyDisplay-Entrance"));
            Assert.Equal(3, loaded.PeekNext("Shop-TV"));
        }
        finally
        {
            try { File.Delete(path); } catch { }
            try { File.Delete(path + ".tmp"); } catch { }
        }
    }

    [Fact]
    public void Store_MigratesOldCategoryKeys()
    {
        var path = Path.Combine(Path.GetTempPath(), "easyd-name-mig-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            File.WriteAllText(path, """
                {"lastCategory":"Entrance","counters":{"Entrance":1,"Counter":3}}
                """);
            var loaded = DeviceNameStore.Load(path);
            Assert.Equal("EasyDisplay-Entrance", loaded.LastBase);
            Assert.Equal(2, loaded.PeekNext("EasyDisplay-Entrance"));
            Assert.Equal(4, loaded.PeekNext("EasyDisplay-Counter"));
            Assert.Equal(1, loaded.PeekNext("EasyDisplay"));
        }
        finally
        {
            try { File.Delete(path); } catch { }
        }
    }
}
