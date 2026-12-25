namespace Good.Sort.App.Infrastructure;

public enum AppKey
{
    Back,
    Undo,
    Redo,
}

/// <summary>Keyboard commands from the platforms for the visible page.</summary>
public static class AppKeys
{
    public static Func<AppKey, bool>? Handler { get; set; }

    public static bool Send(AppKey key) => Handler?.Invoke(key) == true;
}
