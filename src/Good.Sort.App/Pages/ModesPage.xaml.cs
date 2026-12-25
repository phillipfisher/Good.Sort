using Good.Sort.App.Controls;
using Good.Sort.App.Infrastructure;
using Good.Sort.App.Services;
using Good.Sort.Core;

namespace Good.Sort.App.Pages;

public partial class ModesPage : AppPage
{
    private readonly List<(Border Card, Label Rule)> _tiles = [];

    public ModesPage()
    {
        InitializeComponent();
        Prepare();
        foreach (var mode in Names.Modes)
        {
            var picture = new BoardPicture { HeightRequest = 110 };
            picture.Show(Host.Content.PuzzlesOf(mode, Difficulty.Beginner).FirstOrDefault() ?? Generator.Generate(mode, Difficulty.Beginner, 1));
            var name = new Label { Text = Text.Of(mode), HorizontalTextAlignment = TextAlignment.Center };
            name.SetDynamicResource(StyleProperty, "Heading");
            var rule = new Label { Text = Text.RuleOf(mode), HorizontalTextAlignment = TextAlignment.Center };
            rule.SetDynamicResource(StyleProperty, "Note");
            var button = new Button { AutomationId = "mode-" + Names.Of(mode) };
            button.SetDynamicResource(StyleProperty, "Cover");
            SemanticProperties.SetDescription(button, $"{Text.Of(mode)}. {Text.RuleOf(mode)}");
            button.Clicked += async (_, _) => await OpenAsync(new PuzzlesPage(mode));
            var text = new VerticalStackLayout { Spacing = 8, Children = { picture, name, rule }, InputTransparent = true };
            AutomationProperties.SetExcludedWithChildren(text, true);
            var card = new Border { Content = new Grid { Children = { new ContentView { Padding = 14, Content = text, InputTransparent = true }, button } } };
            card.SetDynamicResource(StyleProperty, "Card");
            card.Padding = 0;
            Tiles.Add(card);
            _tiles.Add((card, rule));
        }

        Arrange(400);
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        // Android ignores new columns that are set in the middle of a layout.
        Dispatcher.Dispatch(() => Arrange(width));
    }

    protected override void Refresh()
    {
        Arrange(Width);
        foreach (var (_, rule) in _tiles)
        {
            rule.IsVisible = !Host.Settings.LittleHands;
        }
    }

    private void Arrange(double width)
    {
        if (width <= 0)
        {
            return;
        }

        // The last tile takes the rest of its row, so five tiles never leave a hole.
        var columns = width < 350 ? 1 : width < 720 ? 2 : 3;
        if (columns == Tiles.ColumnDefinitions.Count)
        {
            return;
        }

        Tiles.ColumnDefinitions = [.. Enumerable.Range(0, columns).Select(_ => new ColumnDefinition(GridLength.Star))];
        Tiles.RowDefinitions = [.. Enumerable.Range(0, (_tiles.Count + columns - 1) / columns).Select(_ => new RowDefinition(GridLength.Auto))];
        for (var i = 0; i < _tiles.Count; i++)
        {
            Grid.SetColumn(_tiles[i].Card, i % columns);
            Grid.SetRow(_tiles[i].Card, i / columns);
            Grid.SetColumnSpan(_tiles[i].Card, i == _tiles.Count - 1 ? columns - i % columns : 1);
        }
    }
}
