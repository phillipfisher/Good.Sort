using Good.Sort.App.Controls;
using Good.Sort.App.Infrastructure;
using Good.Sort.App.Services;
using Good.Sort.Core;
using Good.Sort.Rendering;
using Good.Sort.Storage;

namespace Good.Sort.App.Pages;

public partial class PlayPage : AppPage
{
    private readonly SortMode _mode;
    private readonly bool _firstVisit;
    private Board? _board;
    private (Move Move, bool Backwards)? _movement;
    private CancellationTokenSource _work = new();
    private bool _isWorking;
    private bool _helped;
    private bool? _beside;

    public PlayPage(SortMode mode)
    {
        _mode = mode;
        var state = Game?.State;
        _firstVisit = state is not null && state.Receipts.All(r => r.Mode != mode) && state.GeneratedCompleted[(int)mode] == 0
            && state.SessionOf(mode) is null or { MoveCount: 0, History.Count: 0 };
        InitializeComponent();
        Prepare();
        ModeLabel.Text = Text.Of(mode);
        Board.Chosen += OnChosen;
    }

    /// <summary>Asks before an unfinished puzzle of the same mode is replaced. Other modes always keep theirs.</summary>
    internal static async Task<bool> MayReplaceAsync(AppPage page, SortMode mode) =>
        Game?.State.SessionOf(mode) is not { IsSolved: false } session
        || await page.ConfirmAsync(S.ReplaceTitle, Text.Format(S.ReplaceText, Text.Of(mode), Text.NameOf(session.Puzzle)), S.ReplaceYes, S.ReplaceNo);

    protected override void Refresh()
    {
        var game = Game!;
        if (game.Shown.SessionOf(_mode) is not { } session)
        {
            return;
        }

        if (!ReferenceEquals(_board, session.Board))
        {
            Board.Show(session, _movement?.Move, _movement?.Backwards ?? false);
            _board = session.Board;
            StatusLabel.Text = Idle(session);
        }

        _movement = null;
        Board.DragEnabled = game.State.Settings.DragEnabled;
        Board.AcceptsInput = !session.IsSolved && !game.IsSaving && !game.SaveFailed && !_isWorking;
        NameLabel.Text = Text.NameOf(session.Puzzle);
        UndoButton.IsEnabled = session.CanUndo;
        RedoButton.IsEnabled = session.CanRedo;
        HintButton.IsEnabled = !session.IsSolved;
        RestartButton.IsEnabled = !session.IsSolved && session.MoveCount > 0;
        PutBackButton.IsVisible = Board.Scene.Selection is not null;

        // Only what is safely stored counts as done.
        var done = game.State.SessionOf(_mode) is { IsSolved: true } && session.IsSolved;
        DonePanel.IsVisible = done;
        Tools.IsVisible = !done;
        if (done)
        {
            StatusLabel.Text = string.Empty;
            DoneNote.Text = game.State.Settings.LittleHands ? string.Empty : MovesText(session.MoveCount);
            DoneNote.IsVisible = DoneNote.Text.Length > 0;
        }
    }

    protected override async void OnAppearing()
    {
        if (_work.IsCancellationRequested)
        {
            _work.Dispose();
            _work = new CancellationTokenSource();
        }

        base.OnAppearing();
        if (_firstVisit && !_helped)
        {
            _helped = true;
            await HelpAsync(_mode);
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _work.Cancel();
        Board.Cancel();
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width <= 0)
        {
            return;
        }

        var beside = width > height && height < 520;
        if (beside != _beside)
        {
            _beside = beside;
            Dispatcher.Dispatch(() => Arrange(beside));
        }
    }

    /// <summary>On low, wide screens the tools stand beside the board, which needs all the height.</summary>
    private void Arrange(bool beside)
    {
        Stage.ColumnDefinitions = beside ? [new(GridLength.Star), new(new GridLength(190))] : [new(GridLength.Star)];
        foreach (var panel in (View[])[Tools, DonePanel])
        {
            Grid.SetRow(panel, beside ? 0 : 3);
            Grid.SetRowSpan(panel, beside ? 4 : 1);
            Grid.SetColumn(panel, beside ? 1 : 0);
            panel.VerticalOptions = beside ? LayoutOptions.Center : LayoutOptions.Fill;
        }

        Tools.ColumnDefinitions = beside ? [new(GridLength.Star), new(GridLength.Star)] : [new(GridLength.Star), new(GridLength.Star), new(GridLength.Star), new(GridLength.Star)];
        Tools.RowDefinitions = beside ? [new(new GridLength(64)), new(new GridLength(64))] : [new(new GridLength(60))];
        Tools.RowSpacing = 8;
        var buttons = (View[])[UndoButton, RedoButton, HintButton, RestartButton];
        for (var i = 0; i < buttons.Length; i++)
        {
            Grid.SetColumn(buttons[i], beside ? i % 2 : i);
            Grid.SetRow(buttons[i], beside ? i / 2 : 0);
        }
    }

    protected override bool OnKey(AppKey key)
    {
        switch (key)
        {
            case AppKey.Back when Board.Cancel():
                Say(Idle());
                PutBackButton.IsVisible = false;
                return true;
            case AppKey.Undo:
                OnUndo(this, EventArgs.Empty);
                return true;
            case AppKey.Redo:
                OnRedo(this, EventArgs.Empty);
                return true;
            default:
                return false;
        }
    }

    private static string MovesText(int moves) => moves == 1 ? S.MovesOne : Text.Format(S.Moves, moves);

    private static string Idle(GameSession session) => SortGame.Current.Settings.LittleHands ? string.Empty : session.MoveCount == 0 ? Text.RuleOf(session.Puzzle.Mode) : MovesText(session.MoveCount);

    private string Idle() => Game?.Shown.SessionOf(_mode) is { } session ? Idle(session) : string.Empty;

    private void Say(string text)
    {
        StatusLabel.Text = text;
        if (text.Length > 0)
        {
            SemanticScreenReader.Default.Announce(text);
        }
    }

    private async void OnChosen(TapResult result)
    {
        var scene = Board.Scene;
        PutBackButton.IsVisible = scene.Selection is not null;
        switch (result.Kind)
        {
            case TapKind.Selected when scene.Selection is { } spot:
                Say(Text.Format(S.Holding, Text.ItemName(scene.Rules!, scene.Board![spot.Container][spot.Index])));
                break;
            case TapKind.Canceled:
                StatusLabel.Text = Idle();
                break;
            case TapKind.NothingHere:
                Say(S.PickFirst);
                break;
            case TapKind.Refused:
                Say($"{Text.ContainerName(scene.Rules!, result.Target)}: {Text.Why(result.Problem, _mode)}");
                Board.Shake(result.Target);
                break;
            case TapKind.Move:
                await PlayAsync(result.Move!);
                break;
        }
    }

    private async Task PlayAsync(Move move)
    {
        if (Game is not { } game)
        {
            return;
        }

        _movement = (move, false);
        var result = await game.PlayAsync(_mode, move);
        if (result == CommitResult.Busy)
        {
            // Nothing happened, so the board has to look like it.
            _board = null;
            if (IsShown && !game.IsClosed)
            {
                Refresh();
            }
        }

        if (result != CommitResult.Done || !IsShown || game.State.SessionOf(_mode) is not { } session)
        {
            return;
        }

        var rules = session.Rules;
        Host.Feel(session.IsSolved);
        if (!session.IsSolved)
        {
            var target = rules.IndexOf(move.To);
            SemanticScreenReader.Default.Announce(rules.IsComplete(session.Board, target) ? $"{Text.ContainerName(rules, target)}, {S.StateSorted}" : Text.ContainerName(rules, target));
            return;
        }

        SemanticScreenReader.Default.Announce(S.DoneTitle);
        if (!Host.ReduceMotion)
        {
            DonePanel.Opacity = 0;
            DonePanel.Scale = 0.94;
            await Task.WhenAll(DonePanel.FadeToAsync(1, 220), DonePanel.ScaleToAsync(1, 220, Easing.CubicOut));
        }

        // The solved board stays in view for a moment before a reward covers it.
        await Task.Delay(900);
        if (IsShown && !game.IsClosed)
        {
            await ShowRewardAsync();
        }
    }

    private void OnPutBack(object? sender, EventArgs e)
    {
        Board.Cancel();
        PutBackButton.IsVisible = false;
        StatusLabel.Text = Idle();
    }

    private async void OnUndo(object? sender, EventArgs e)
    {
        if (Game is { IsSaving: false, SaveFailed: false } game && !_isWorking && game.State.SessionOf(_mode) is { CanUndo: true } session)
        {
            _movement = (session.History[session.Cursor - 1], true);
            await game.UndoAsync(_mode);
        }
    }

    private async void OnRedo(object? sender, EventArgs e)
    {
        if (Game is { IsSaving: false, SaveFailed: false } game && !_isWorking && game.State.SessionOf(_mode) is { CanRedo: true } session)
        {
            _movement = (session.History[session.Cursor], false);
            await game.RedoAsync(_mode);
        }
    }

    private async void OnHint(object? sender, EventArgs e)
    {
        if (_isWorking || Game is not { } game)
        {
            return;
        }

        Board.Cancel();
        _isWorking = true;
        Refresh();
        StatusLabel.Text = S.HintSearching;
        var hint = await game.HintAsync(_mode, cancellationToken: _work.Token);
        _isWorking = false;
        if (!IsShown || game.IsClosed)
        {
            return;
        }

        Refresh();
        if (hint.Move is { } move && Board.Scene.Rules is { } rules && Board.Scene.Board is { } board)
        {
            Board.ShowHint(move);
            var from = rules.IndexOf(move.From);
            Say(Text.Format(S.HintMove, Text.ItemName(rules, board[from][move.Index]), Text.ContainerName(rules, rules.IndexOf(move.To))));
        }
        else
        {
            Say(hint.Result == CommitResult.NotAllowed ? S.HintNone : Idle());
        }
    }

    private async void OnRestart(object? sender, EventArgs e)
    {
        if (!_isWorking && await AskAsync(S.RestartTitle, S.RestartText, S.Restart, S.RestartNo) && Game is { } game)
        {
            await game.RestartAsync(_mode);
        }
    }

    private async void OnHelp(object? sender, EventArgs e) => await HelpAsync(_mode);

    private async void OnAgain(object? sender, EventArgs e)
    {
        if (Game is { } game)
        {
            await game.RestartAsync(_mode);
        }
    }

    private async void OnNext(object? sender, EventArgs e)
    {
        if (_isWorking || Game is not { } game || game.State.SessionOf(_mode)?.Puzzle is not { } puzzle)
        {
            return;
        }

        if (Host.Content.After(puzzle) is { } next)
        {
            await game.StartAsync(next);
            return;
        }

        _isWorking = true;
        NextButton.IsEnabled = false;
        NextButton.Text = S.Creating;
        await game.StartGeneratedAsync(_mode, puzzle.Difficulty, _work.Token);
        _isWorking = false;
        NextButton.IsEnabled = true;
        NextButton.Text = S.Next;
        if (IsShown && !game.IsClosed)
        {
            Refresh();
        }
    }

    private async void OnChoose(object? sender, EventArgs e)
    {
        // Continue from the main menu skips the puzzle list, so it is put below first.
        if (Navigation.NavigationStack.Count < 2 || Navigation.NavigationStack[^2] is not PuzzlesPage)
        {
            Navigation.InsertPageBefore(new PuzzlesPage(_mode), this);
        }

        await GoBackAsync();
    }
}
