using System.Xml.Linq;
using Good.Sort.Storage;

namespace Good.Sort.Tests;

public class AppColorTests
{
    /// <summary>XAML needs the theme colors as resources, so they are written twice. They must stay the same.</summary>
    [Fact]
    public void AppResourcesAreTheThemeColors()
    {
        var theme = SortTheme.Parse(File.ReadAllBytes(Path.Combine(TestFiles.Content, "content", "toy-box.theme.json")));
        var app = XDocument.Load(Path.Combine(TestFiles.Root, "src", "Good.Sort.App", "App.xaml"));
        XNamespace x = "http://schemas.microsoft.com/winfx/2009/xaml";
        var colors = app.Descendants().Where(e => e.Name.LocalName == "Color").ToDictionary(e => (string)e.Attribute(x + "Key")!, e => Convert.ToUInt32(e.Value.Trim('#'), 16) & 0xFFFFFF);
        foreach (var (suffix, expected) in new[] { ("Light", theme.Light), ("Dark", theme.Dark) })
        {
            Assert.Equal(expected.Surface & 0xFFFFFF, colors["Surface" + suffix]);
            Assert.Equal(expected.Panel & 0xFFFFFF, colors["Panel" + suffix]);
            Assert.Equal(expected.Ink & 0xFFFFFF, colors["Ink" + suffix]);
            Assert.Equal(expected.Muted & 0xFFFFFF, colors["Muted" + suffix]);
            Assert.Equal(expected.Outline & 0xFFFFFF, colors["Outline" + suffix]);
            Assert.Equal(expected.Accent & 0xFFFFFF, colors["Accent" + suffix]);
            Assert.Equal(expected.Success & 0xFFFFFF, colors["Success" + suffix]);
        }
    }

    /// <summary>A key with a typing error would only fail when the page opens.</summary>
    [Fact]
    public void EveryStaticResourceExists()
    {
        var folder = Path.Combine(TestFiles.Root, "src", "Good.Sort.App");
        var keys = System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(Path.Combine(folder, "App.xaml")), "x:Key=\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToHashSet();
        foreach (var file in Directory.EnumerateFiles(folder, "*.xaml", SearchOption.AllDirectories).Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal) && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)))
        {
            foreach (System.Text.RegularExpressions.Match use in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(file), @"\{StaticResource (\w+)\}"))
            {
                Assert.True(keys.Contains(use.Groups[1].Value), $"{Path.GetFileName(file)} uses {use.Groups[1].Value}");
            }
        }
    }
}
