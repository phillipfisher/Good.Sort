using Good.Frame;
using Good.Sort.App.Infrastructure;
using Good.Sort.App.Services;
using SkiaSharp.Views.Maui.Controls.Hosting;
#if WINDOWS
using Microsoft.Maui.LifecycleEvents;
#endif

namespace Good.Sort.App;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
#if WINDOWS && DEBUG
        // Tests with real players use a family database of their own.
        if (Environment.GetEnvironmentVariable("GOODFAMILY_TEST_STORE") is { Length: > 0 } store)
        {
            Good.Family.Client.FamilyClientServices.UseTestStore(store);
        }
#endif
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseSkiaSharp()
            .UseGoodFrame<SortGame>("good-sort", Theme.Family);
#if WINDOWS
        builder.ConfigureLifecycleEvents(events => events.AddWindows(windows => windows.OnWindowCreated(WindowsWindowing.Configure)));
#endif
        return builder.Build();
    }
}
