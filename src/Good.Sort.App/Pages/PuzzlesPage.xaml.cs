using Good.Sort.App.Controls;
using Good.Sort.App.Infrastructure;
using Good.Sort.App.Services;
using Good.Sort.Core;
using Good.Sort.Storage;

namespace Good.Sort.App.Pages;

public partial class PuzzlesPage : AppPage
{
    private readonly SortMode _mode;
    private readonly List<Button> _tiers = [];
    private Difficulty _difficulty;
    private Difficulty? _shown;
    private CancellationTokenSource? _creating;

    public PuzzlesPage(SortMode mode)
    {
        _mode = mode;
        InitializeComponent();
        Prepare();
        TitleLabel.Text = Text.Of(mode);
        RuleLabel.Text = Text.RuleOf(mode);
        _difficulty = Game?.State.SessionOf(mode)?.Puzzle.Difficulty ?? Difficulty.Beginner;
        var columns = TextScale.Current > 1.3 ? 2 : 3;
        Tiers.ColumnDefinitions = [.. Enumerable.Range(0, columns).Select(_ => new ColumnDefinition(GridLength.Star))];
        foreach (var difficulty in Names.Difficulties)
        {
            var button = new Button { Text = Text.Of(difficulty), Padding = new Thickness(4, 8), FontSize = 16, LineBreakMode = LineBreakMode.NoWrap, AutomationId = "tier-" + Names.Of(difficulty) };
            button.Clicked += (_, _) =>
            {
                _difficulty = difficulty;
                Refresh();
            };
            _tiers.Add(button);
            // Equal cells: a button does not measure itself again when only its style changes.
            Tiers.Add(button, (_tiers.Count - 1) % columns, (_tiers.Count - 1) / columns);
        }
    }

    protected override void Refresh()
    {
        var state = Game!.Shown;
        var session = state.SessionOf(_mode) is { IsSolved: false } unfinished ? unfinished : null;
        ContinueButton.IsVisible = session is not null;
        if (session is not null)
        {
            ContinueButton.Text = $"{S.Continue}\n{Text.NameOf(session.Puzzle)}";
        }

        for (var i = 0; i < _tiers.Count; i++)
        {
            var selected = Names.Difficulties[i] == _difficulty;
            _tiers[i].SetDynamicResource(StyleProperty, selected ? "Primary" : "Secondary");
            _tiers[i].Text = selected ? "✓ " + Text.Of(Names.Difficulties[i]) : Text.Of(Names.Difficulties[i]);
            SemanticProperties.SetDescription(_tiers[i], selected ? $"{Text.Of(Names.Difficulties[i])}, {S.StateSelected}" : Text.Of(Names.Difficulties[i]));
        }

        var little = Host.Settings.LittleHands;
        NewNote.IsVisible = !little && _creating is null;
        RuleLabel.IsVisible = !little;
        var playable = Host.Content.IsPlayable(_mode);
        UnavailableLabel.IsVisible = !playable;
        NewButton.IsVisible = playable;
        var puzzles = playable ? Host.Content.PuzzlesOf(_mode, _difficulty) : [];
        StartersLabel.IsVisible = puzzles.Count > 0;
        if (_shown != _difficulty || Starters.Count == 0)
        {
            _shown = _difficulty;
            Starters.Clear();
            for (var i = 0; i < puzzles.Count; i++)
            {
                Starters.Add(CreateCard(puzzles[i], state.ReceiptOf(puzzles[i].Id)), i % 2, i / 2);
            }
        }
    }

    protected override void OnAppearing()
    {
        // Check marks may be new after playing.
        _shown = null;
        base.OnAppearing();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _creating?.Cancel();
    }

    private Border CreateCard(Puzzle puzzle, Receipt? receipt)
    {
        var picture = new BoardPicture { HeightRequest = 120 };
        picture.Show(puzzle);
        var name = new Label { Text = Text.NameOf(puzzle), HorizontalTextAlignment = TextAlignment.Center };
        name.SetDynamicResource(StyleProperty, "Heading");
        var result = receipt is null ? S.NotYet : Text.Format(S.BestMoves, receipt.BestMoves);
        var note = new Label { Text = receipt is null ? result : "✓ " + result, HorizontalTextAlignment = TextAlignment.Center, IsVisible = !Host.Settings.LittleHands || receipt is not null };
        note.SetDynamicResource(StyleProperty, "Note");
        if (Host.Settings.LittleHands && receipt is not null)
        {
            note.Text = "✓";
        }

        var button = new Button { AutomationId = puzzle.Id };
        button.SetDynamicResource(StyleProperty, "Cover");
        SemanticProperties.SetDescription(button, $"{Text.NameOf(puzzle)}, {(receipt is null ? result : $"{S.Solved}, {result}")}");
        button.Clicked += async (_, _) =>
        {
            if (await PlayPage.MayReplaceAsync(this, _mode) && Game is { } game && await game.StartAsync(puzzle) == CommitResult.Done)
            {
                await OpenAsync(new PlayPage(_mode));
            }
        };
        var text = new VerticalStackLayout { Spacing = 6, Children = { picture, name, note }, InputTransparent = true };
        AutomationProperties.SetExcludedWithChildren(text, true);
        var card = new Border { Content = new Grid { Children = { new ContentView { Padding = 12, Content = text, InputTransparent = true }, button } } };
        card.SetDynamicResource(StyleProperty, "Card");
        card.Padding = 0;
        return card;
    }

    private async void OnContinue(object? sender, EventArgs e) => await OpenAsync(new PlayPage(_mode));

    private async void OnHelp(object? sender, EventArgs e) => await HelpAsync(_mode);

    private async void OnNew(object? sender, EventArgs e)
    {
        if (_creating is not null || Game is not { } game || !await PlayPage.MayReplaceAsync(this, _mode))
        {
            return;
        }

        using var creating = _creating = new CancellationTokenSource();
        NewButton.IsEnabled = false;
        Busy.IsVisible = Busy.IsRunning = true;
        var result = await game.StartGeneratedAsync(_mode, _difficulty, creating.Token);
        _creating = null;
        NewButton.IsEnabled = true;
        Busy.IsVisible = Busy.IsRunning = false;
        if (result == CommitResult.Done && IsShown)
        {
            await OpenAsync(new PlayPage(_mode));
        }
    }
}
