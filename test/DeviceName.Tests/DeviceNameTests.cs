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
    [InlineData("Café-1", "Caf-1")]
    [InlineData("---", "")]
    [InlineData("", "")]
    [InlineData("   ", "")]
    [InlineData("Window-Display-Front-Lobby-Extra", "Window-Display-Front")]
    public void SanitizeCategory(string input, string expected)
        => Assert.Equal(expected, DeviceName.SanitizeCategory(input));

    [Fact]
    public void SanitizeCategory_TruncatesTo20_WithoutTrailingHyphen()
    {
        var s = DeviceName.SanitizeCategory("This-is-a-very-long-category-name");
        Assert.True(s.Length <= 20);
        Assert.False(s.EndsWith("-"));
        Assert.Equal("This-is-a-very-long", s);
    }

    [Fact]
    public void Format_UsesPrefixAndTwoDigits()
    {
        Assert.Equal("EasyDisplay-Entrance-01", DeviceName.Format("Entrance", 1));
        Assert.Equal("EasyDisplay-Menu-Board-12", DeviceName.Format("Menu Board", 12));
        Assert.Equal("", DeviceName.Format("!!!", 1));
        Assert.True(DeviceName.IsValidFullName("EasyDisplay-Entrance-01"));
        Assert.False(DeviceName.IsValidFullName("Entrance-01"));
    }

    [Fact]
    public void Store_IncrementsPerCategory_AndPersists()
    {
        var path = Path.Combine(Path.GetTempPath(), "easyd-name-test-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var store = DeviceNameStore.Load(path);
            Assert.Equal(1, store.PeekNext("Entrance"));
            store.Record("Entrance", 1);
            store.Save(path);
            Assert.Equal(2, store.PeekNext("Entrance"));
            Assert.Equal(1, store.PeekNext("Counter"));

            store.Record("Entrance", 5);
            store.Save(path);
            var loaded = DeviceNameStore.Load(path);
            Assert.Equal("Entrance", loaded.LastCategory);
            Assert.Equal(6, loaded.PeekNext("Entrance"));
            Assert.Equal(1, loaded.PeekNext("counter")); // different category
            loaded.Record("Counter", 2);
            loaded.Save(path);
            loaded = DeviceNameStore.Load(path);
            Assert.Equal(3, loaded.PeekNext("Counter"));
            Assert.Equal(6, loaded.PeekNext("entrance"));
        }
        finally
        {
            try { File.Delete(path); } catch { }
            try { File.Delete(path + ".tmp"); } catch { }
        }
    }
}
