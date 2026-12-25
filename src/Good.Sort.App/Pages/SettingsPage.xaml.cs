using Good.Sort.App.Infrastructure;
using Good.Sort.Core;

namespace Good.Sort.App.Pages;

public partial class SettingsPage : AppPage
{
    private bool _updating;

    public SettingsPage()
    {
        InitializeComponent();
        Prepare();
        AppearancePicker.ItemsSource = new List<string> { S.AppearanceSystem, S.AppearanceLight, S.AppearanceDark };
        HapticsGroup.IsVisible = HapticFeedback.Default.IsSupported && !OperatingSystem.IsWindows();
    }

    protected override void Refresh()
    {
        var settings = Game!.Shown.Settings;
        _updating = true;
        LittleSwitch.IsToggled = settings.LittleHands;
        DragSwitch.IsToggled = settings.DragEnabled;
        MotionSwitch.IsToggled = settings.ReducedMotion == ReducedMotion.On;
        HapticsSwitch.IsToggled = settings.Haptics;
        AppearancePicker.SelectedIndex = (int)settings.Appearance;
        _updating = false;
        FramesButton.IsVisible = Game.Shown.EarnedFrames.Length > 0 && Host.Frames.Count > 0;
    }

    private async void Change(Func<PlayerSettings, PlayerSettings> change)
    {
        if (_updating || Game is not { } game)
        {
            return;
        }

        await game.SetAsync(change);
        Host.ApplySettings();
        if (IsShown && !game.IsClosed)
        {
            // Shows what is really stored, also when the change came too early or could not be saved.
            Refresh();
        }
    }

    private void OnLittle(object? sender, ToggledEventArgs e) => Change(s => s.WithLittleHands(e.Value));

    private void OnDrag(object? sender, ToggledEventArgs e) => Change(s => s with { DragEnabled = e.Value });

    private void OnMotion(object? sender, ToggledEventArgs e) => Change(s => s with { ReducedMotion = e.Value ? ReducedMotion.On : ReducedMotion.System });

    private void OnHaptics(object? sender, ToggledEventArgs e) => Change(s => s with { Haptics = e.Value });

    private void OnAppearance(object? sender, EventArgs e)
    {
        if (AppearancePicker.SelectedIndex >= 0)
        {
            var appearance = (Appearance)AppearancePicker.SelectedIndex;
            Change(s => s with { Appearance = appearance });
        }
    }

    private async void OnFrames(object? sender, EventArgs e) => await HomePage.ShowFramesAsync(Navigation);

    private async void OnAbout(object? sender, EventArgs e) => await OpenAsync(new AboutPage());
}
