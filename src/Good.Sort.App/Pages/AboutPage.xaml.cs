using System.Reflection;
using Good.Family.Client;
using Good.Sort.App.Infrastructure;
using Good.Sort.App.Services;
using Good.Sort.Storage;

namespace Good.Sort.App.Pages;

public partial class AboutPage : AppPage
{
    private string? _open;

    public AboutPage()
    {
        InitializeComponent();
        Prepare();
        var data = typeof(AboutPage).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().ToLookup(a => a.Key, a => a.Value);
        VersionLabel.Text = $"{Text.Format(S.Version, data["DisplayVersion"].First()!, data["BuildNumber"].First()!)}\n{Text.Format(S.ContentVersion, ContentLock.Current.Commit[..7])}";
    }

    private async void OnFamily(object? sender, EventArgs e)
    {
        if (!await Service<IFamilyAppLauncher>().OpenAsync())
        {
            await TellAsync(S.OpenFamily, S.FamilyMissing);
        }
    }

    private async void OnPrivacy(object? sender, EventArgs e) => await ShowDocumentAsync("privacy.md");

    private async void OnLicenses(object? sender, EventArgs e) => await ShowDocumentAsync("notices.md");

    private async Task ShowDocumentAsync(string name)
    {
        _open = _open == name ? null : name;
        DocumentLabel.IsVisible = _open is not null;
        if (_open is null)
        {
            return;
        }

        using var reader = new StreamReader(await FileSystem.Current.OpenAppPackageFileAsync(name));
        DocumentLabel.Text = (await reader.ReadToEndAsync()).Replace("# ", string.Empty, StringComparison.Ordinal).Replace("#", string.Empty, StringComparison.Ordinal).Replace("**", string.Empty, StringComparison.Ordinal);
    }
}
