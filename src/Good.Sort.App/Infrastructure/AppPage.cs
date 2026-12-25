using Good.Family.Client;
using Good.Frame.Controls;
using Good.Sort.App.Controls;
using Good.Sort.App.Services;
using Good.Sort.Core;
using Good.Sort.Storage;

namespace Good.Sort.App.Infrastructure;

/// <summary>
/// Base of every page: safe areas, the playtime notice, questions above the content, keyboard commands, and the message that
/// stays until a failed save worked.
/// </summary>
public abstract class AppPage : ContentPage
{
    private readonly Grid _root = new() { SafeAreaEdges = SafeAreaEdges.None };
    private readonly ContentView _body = new() { SafeAreaEdges = SafeAreaEdges.All };
    private Sheet? _sheet;
    private bool _asksToSave;
    private PlayerGame? _watched;

    protected static SortGame Host => SortGame.Current;

    protected static PlayerGame? Game => SortGame.Current.Game;

    protected static FamilyClient Family => Service<FamilyClient>();

    protected bool IsShown { get; private set; }

    protected static T Service<T>()
        where T : notnull => IPlatformApplication.Current!.Services.GetRequiredService<T>();

    /// <summary>Called after InitializeComponent: puts the page's own content below everything shared.</summary>
    protected void Prepare()
    {
        NavigationPage.SetHasNavigationBar(this, false);
#if WINDOWS
        NavigationPage.SetHasBackButton(this, false);
#endif
        SafeAreaEdges = SafeAreaEdges.None;
        this.SetAppThemeColor(BackgroundColorProperty, Theme.Light.Background, Theme.Dark.Background);
        var content = Content;
        Content = null;
        _body.Content = content;
        _root.Add(_body);
        _root.Add(new Grid { SafeAreaEdges = SafeAreaEdges.All, InputTransparent = true, CascadeInputTransparent = false, Children = { new FamilyNotices() } });
        Content = _root;
    }

    /// <summary>Shows what the game is now. Called whenever the page appears and after every change.</summary>
    protected virtual void Refresh()
    {
    }

    protected virtual bool OnKey(AppKey key) => false;

    protected virtual Task GoBackAsync() => Navigation.NavigationStack.Count > 1 ? Navigation.PopAsync(!Host.ReduceMotion) : Task.CompletedTask;

    protected Task OpenAsync(Page page) => Navigation.PushAsync(page, !Host.ReduceMotion);

    protected async void OnBackClicked(object? sender, EventArgs e) => await GoBackAsync();

    protected Task<bool> AskAsync(string title, string message, string yes, string no) => ShowAsync(new Sheet(title, message, yes, no));

    internal Task<bool> ConfirmAsync(string title, string message, string yes, string no) => AskAsync(title, message, yes, no);

    protected Task TellAsync(string title, string message) => ShowAsync(new Sheet(title, message, S.Ok, null));

    protected Task HelpAsync(SortMode mode)
    {
        var demo = BoardPicture.CreateDemo(mode);
        demo.HeightRequest = 240;
        SemanticProperties.SetDescription(demo, S.HelpDemo);
        var text = Host.Settings.DragEnabled ? $"{Text.HelpOf(mode)} {S.HelpDrag}" : Text.HelpOf(mode);
        return ShowAsync(new Sheet(Text.Of(mode), text, S.Skip, null, demo));
    }

    protected async Task<bool> ShowAsync(Sheet sheet)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        if (_sheet is not null)
        {
            return false;
        }

        _sheet = sheet;
        _root.Add(sheet);
        SetBodyEnabled(false);
        var result = await sheet.Result;
        _root.Remove(sheet);
        _sheet = null;
        SetBodyEnabled(true);
        return result;
    }

    /// <summary>Congratulates for a new frame once. It is marked as told before it is shown, so it can never come twice.</summary>
    protected async Task ShowRewardAsync()
    {
        if (Game is not { } game || game.State.NextAnnouncement is not { } id || Host.Frames.FirstOrDefault(f => f.Id == id) is not { } frame)
        {
            return;
        }

        if (await game.AnnounceAsync(id) == CommitResult.Done && IsShown
            && await Good.Frame.Frames.FrameRewardPage.ShowAsync(Navigation, frame, Family, FrameText) && !game.IsClosed)
        {
            await game.EquipAsync(id);
        }
    }

    protected static Good.Frame.Frames.AvatarFrameStrings FrameText => new()
    {
        Unlocked = S.FrameUnlocked,
        Equip = S.FrameEquip,
        Later = S.FrameLater,
        Choose = S.FrameChoose,
        None = S.FrameNone,
        Done = S.FrameDone,
        Equipped = S.FrameEquipped,
    };

    protected override void OnAppearing()
    {
        base.OnAppearing();
        IsShown = true;
        AppKeys.Handler = Handle;
        Watch(Game);
        OnGameChanged(this, EventArgs.Empty);
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        IsShown = false;
        Watch(null);
        _sheet?.Dismiss();
    }

    protected override bool OnBackButtonPressed()
    {
        if (_sheet is not null || Navigation.NavigationStack.Count > 1)
        {
            Handle(AppKey.Back);
            return true;
        }

        return base.OnBackButtonPressed();
    }

    private bool Handle(AppKey key)
    {
        if (_sheet is { } sheet)
        {
            if (key == AppKey.Back)
            {
                sheet.Dismiss();
            }

            return true;
        }

        if (OnKey(key))
        {
            return true;
        }

        if (key == AppKey.Back && Navigation.NavigationStack.Count > 1)
        {
            _ = GoBackAsync();
            return true;
        }

        return false;
    }

    private void Watch(PlayerGame? game)
    {
        if (_watched is not null)
        {
            _watched.Changed -= OnGameChanged;
        }

        _watched = game;
        if (game is not null)
        {
            game.Changed += OnGameChanged;
        }
    }

    private void OnGameChanged(object? sender, EventArgs e)
    {
        if (Game is not { IsClosed: false } game)
        {
            return;
        }

        Refresh();
        if (game.SaveFailed && !_asksToSave)
        {
            _ = SaveAgainAsync(game);
        }
    }

    /// <summary>Nothing else can be done until the last action is saved, so the question stays until that worked.</summary>
    private async Task SaveAgainAsync(PlayerGame game)
    {
        _asksToSave = true;
        _sheet?.Dismiss();
        await Task.Yield();
        while (IsShown && !game.IsClosed && game.SaveFailed)
        {
            await ShowAsync(new Sheet(S.SaveFailedTitle, S.SaveFailedText, S.TryAgain, null));
            if (IsShown && !game.IsClosed)
            {
                await game.RetryAsync();
            }
        }

        _asksToSave = false;
    }

    private void SetBodyEnabled(bool enabled)
    {
        _body.IsEnabled = enabled;
        _body.InputTransparent = !enabled;
        AutomationProperties.SetExcludedWithChildren(_body, !enabled);
    }
}
