using Good.Frame.Frames;
using Good.Sort.App.Controls;
using Good.Sort.App.Infrastructure;
using Good.Sort.App.Services;
using Good.Sort.Core;
using Good.Sort.Storage;

namespace Good.Sort.App.Pages;

public partial class HomePage : AppPage
{
    private bool _greeted;

    public HomePage()
    {
        InitializeComponent();
        Prepare();
    }

    internal static async Task ShowFramesAsync(INavigation navigation)
    {
        if (Game is not { } game)
        {
            return;
        }

        var page = new FrameGalleryPage(Host.Frames, new AvatarFrameState(game.State.EarnedFrames, game.State.EquippedFrame), Family, id => game.EquipAsync(id), FrameText);
        await navigation.PushModalAsync(page);
    }

    protected override void Refresh()
    {
        var state = Game!.Shown;
        Badge.AvatarFrame = Host.Frames.FirstOrDefault(f => f.Id == state.EquippedFrame);
        var session = Game.NeedsChoice ? null : state.ToContinue;
        ContinueButton.IsVisible = session is not null;
        if (session is not null)
        {
            ContinueButton.Text = $"{S.Continue}\n{Text.Format(S.ContinueCard, Text.Of(session.Puzzle.Mode), Text.NameOf(session.Puzzle))}";
            Picture.Show(session.Puzzle, session.Board);
        }
        else
        {
            Picture.Show(Host.Content.Puzzles.FirstOrDefault(p => p.Mode == (state.LastMode ?? SortMode.Color)) ?? Generator.Generate(SortMode.Color, Difficulty.Easy, 1));
        }

        PlayButton.SetDynamicResource(StyleProperty, session is null ? "Primary" : "Secondary");
        var made = state.GeneratedCompleted.Sum(n => (long)n);
        var lines = new List<string>();
        if (state.Receipts.Length > 0)
        {
            lines.Add(Text.Format(S.ProgressHome, state.Receipts.Length, Host.Content.Puzzles.Count));
        }

        if (made > 0)
        {
            lines.Add(made == 1 ? S.ProgressMadeOne : Text.Format(S.ProgressMade, made));
        }

        ProgressLabel.Text = string.Join(" · ", lines);
        ProgressLabel.IsVisible = lines.Count > 0;
        FramesButton.IsVisible = state.EarnedFrames.Length > 0 && Host.Frames.Count > 0;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_greeted || Game is not { } game)
        {
            return;
        }

        _greeted = true;
        if (game.NeedsChoice)
        {
            var use = await AskAsync(S.UnfinishedTitle, S.UnfinishedText, S.UnfinishedYes, S.UnfinishedNo);
            if (IsShown)
            {
                await game.ChooseAsync(use);
            }

            return;
        }

        if (Host.HasRecoveryNotice)
        {
            Host.HasRecoveryNotice = false;
            await TellAsync(S.RecoveredTitle, S.RecoveredText);
        }

        // Only when the app stopped between earning a frame and showing it.
        await ShowRewardAsync();
    }

    private async void OnContinue(object? sender, EventArgs e)
    {
        if (Game?.State.ToContinue is { } session)
        {
            await OpenAsync(new PlayPage(session.Puzzle.Mode));
        }
    }

    private async void OnPlay(object? sender, EventArgs e) => await OpenAsync(new ModesPage());

    private async void OnFrames(object? sender, EventArgs e) => await ShowFramesAsync(Navigation);

    private async void OnSettings(object? sender, EventArgs e) => await OpenAsync(new SettingsPage());

    private async void OnAbout(object? sender, EventArgs e) => await OpenAsync(new AboutPage());
}
