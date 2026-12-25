using Good.Family.Client;
using Good.Sort.Core;

namespace Good.Sort.App.Infrastructure;

/// <summary>The Toy Box colors for the shared player screens.</summary>
public static class Theme
{
    public static FamilyPalette Light { get; } = new(Hex("#F6F2E9"), Hex("#FFFFFF"), Hex("#202B3C"), Hex("#4D6070"), Hex("#176D76"), Hex("#FFFFFF"), Hex("#536779"), Hex("#A3342B"));

    public static FamilyPalette Dark { get; } = new(Hex("#14202D"), Hex("#243447"), Hex("#F6F2E9"), Hex("#C3CDD8"), Hex("#79DBCD"), Hex("#14202D"), Hex("#A8BECF"), Hex("#FFB4AE"));

    public static FamilyTheme Family { get; } = new(Light, Dark);

    public static bool IsDark => Application.Current?.RequestedTheme == AppTheme.Dark;

    public static void Apply(Appearance appearance)
    {
        if (Application.Current is { } app)
        {
            app.UserAppTheme = appearance switch
            {
                Appearance.Light => AppTheme.Light,
                Appearance.Dark => AppTheme.Dark,
                _ => AppTheme.Unspecified,
            };
        }
    }

    private static Color Hex(string value) => Color.FromArgb(value);
}
