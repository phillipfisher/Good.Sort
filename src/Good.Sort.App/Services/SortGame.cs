using Good.Family.Client;
using Good.Family.Core;
using Good.Frame;
using Good.Sort.App.Infrastructure;
using Good.Sort.Core;
using Good.Sort.Host;
using Good.Sort.Rendering;
using Good.Sort.Storage;

namespace Good.Sort.App.Services;

/// <summary>Good Sort as Good.Frame sees it, and what the pages share: the content, its art and the current player's game.</summary>
public sealed class SortGame : PlayerHost, IGoodGame
{
    private static readonly Lazy<(ContentLibrary Content, BoardArt Art)> Loaded = new(() =>
    {
        var content = ContentLibrary.Load(new PackagedContent());
        return (content, new BoardArt(content));
    });

    private IReadOnlyList<AvatarFrame>? _frames;

    public SortGame()
        : base(Path.Combine(FileSystem.Current.AppDataDirectory, "players-data")) => Current = this;

    public static SortGame Current { get; private set; } = null!;

    public ContentLibrary Content => Loaded.Value.Content;

    public BoardArt Art => Loaded.Value.Art;

    public IReadOnlyList<AvatarFrame> Frames => _frames ??= [.. Content.Frames.Select(f => new AvatarFrame(f.Id, f.Name, ImageSource.FromStream(() => new MemoryStream(f.Png, writable: false))))];

    public PlayerSettings Settings => Game?.Shown.Settings ?? PlayerSettings.Default;

    public bool ReduceMotion => Settings.ReducedMotion == ReducedMotion.On || PlatformMotion.IsReduceMotionEnabled();

    /// <summary>True once after a damaged save was replaced by its backup.</summary>
    public bool HasRecoveryNotice { get; set; }

    /// <summary>The games whose first help this player saw since the profile was opened. Not saved: a finished puzzle ends it for good.</summary>
    public HashSet<SortMode> Helped { get; } = [];

    public override async Task LoadAsync(ProfileSummary profile, CancellationToken cancellationToken)
    {
        // Checks and decodes the content once, off the UI thread, before the menu appears.
        try
        {
            await Task.Run(() => Loaded.Value, cancellationToken);
        }
        catch (Exception ex) when (ex is InvalidDataFormatException or IOException)
        {
            Tell(S.ContentDamagedTitle, S.ContentDamagedText);
            throw;
        }

        await base.LoadAsync(profile, cancellationToken);
        Helped.Clear();
        HasRecoveryNotice = Game?.Kind == LoadKind.Recovered;
    }

    public Page CreateMainPage(ProfileSummary player)
    {
        ApplySettings();
        return App.CreateRoot();
    }

    public void ApplySettings() => Theme.Apply(Settings.Appearance);

    /// <summary>A light tap for something that worked. Follows the player's choice and the system's settings.</summary>
    public void Feel(bool strong = false)
    {
        if (!Settings.Haptics)
        {
            return;
        }

#if ANDROID
        // Through the window: this follows the system's touch feedback setting and, unlike MAUI's API, needs no permission.
        Platform.CurrentActivity?.Window?.DecorView.PerformHapticFeedback(strong ? Android.Views.FeedbackConstants.LongPress : Android.Views.FeedbackConstants.KeyboardTap);
#else
        try
        {
            if (HapticFeedback.Default.IsSupported)
            {
                HapticFeedback.Default.Perform(strong ? HapticFeedbackType.LongPress : HapticFeedbackType.Click);
            }
        }
        catch (FeatureNotSupportedException)
        {
            // Never a reason to interrupt play.
        }
#endif
    }

    protected override string? Describe(int solved) => solved switch
    {
        0 => null,
        1 => S.ProgressOne,
        _ => Text.Format(S.ProgressMany, solved),
    };

    protected override AvatarFrame? FrameOf(string? id)
    {
        try
        {
            return id is null ? null : Frames.FirstOrDefault(f => f.Id == id);
        }
        catch (Exception ex) when (ex is InvalidDataFormatException or IOException)
        {
            return null;
        }
    }

    protected override void OnLoadFailed(LoadProblem problem) => Tell(S.SaveDamagedTitle, problem == LoadProblem.NewerVersion ? S.SaveNewerText : S.SaveDamagedText);

    protected override void OnGameChanged()
    {
        if (Game is null)
        {
            MainThread.BeginInvokeOnMainThread(() => Theme.Apply(Appearance.System));
        }
    }

    /// <summary>Explains above the shared screen, which itself only knows that opening failed. Does not wait.</summary>
    private static void Tell(string title, string message) => MainThread.BeginInvokeOnMainThread(async () =>
    {
        if (Application.Current?.Windows.FirstOrDefault()?.Page is { } page)
        {
            await page.DisplayAlertAsync(title, message, S.Ok);
        }
    });

    private sealed class PackagedContent : IContentSource
    {
        public Stream Open(string path) => FileSystem.Current.OpenAppPackageFileAsync("GoodSortContent/" + path).GetAwaiter().GetResult();
    }
}
