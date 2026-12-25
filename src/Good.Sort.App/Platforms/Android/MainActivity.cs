using Android.App;
using Android.Content.PM;
using Android.Views;
using Good.Sort.App.Infrastructure;

namespace Good.Sort.App;

[Activity(
    Theme = "@style/Maui.SplashTheme",
    MainLauncher = true,
    Exported = true,
    LaunchMode = LaunchMode.SingleTask,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden | ConfigChanges.Navigation)]
public class MainActivity : MauiAppCompatActivity
{
    public override bool OnKeyDown(Keycode keyCode, KeyEvent? e)
    {
        AppKey? key = keyCode switch
        {
            Keycode.Escape => AppKey.Back,
            Keycode.Z when e?.IsCtrlPressed == true => e.IsShiftPressed ? AppKey.Redo : AppKey.Undo,
            Keycode.Y when e?.IsCtrlPressed == true => AppKey.Redo,
            _ => null,
        };
        return (key is { } command && AppKeys.Send(command)) || base.OnKeyDown(keyCode, e);
    }
}
