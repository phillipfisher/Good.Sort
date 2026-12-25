using Good.Sort.App.Infrastructure;
using SkiaSharp;

namespace Good.Sort.App.Controls;

public enum Icon
{
    None,
    Back,
    Undo,
    Redo,
    Hint,
    Restart,
    Help,
}

/// <summary>A real button with a drawn icon and, unless it is compact, its name below.</summary>
public sealed class IconButton : Grid
{
    public static readonly BindableProperty IconProperty = BindableProperty.Create(nameof(Icon), typeof(Icon), typeof(IconButton), Icon.None, propertyChanged: (b, _, value) => ((IconButton)b).SetIcon((Icon)value));
    public static readonly BindableProperty TextProperty = BindableProperty.Create(nameof(Text), typeof(string), typeof(IconButton), string.Empty, propertyChanged: (b, _, _) => ((IconButton)b).Update());
    public static readonly BindableProperty IsCompactProperty = BindableProperty.Create(nameof(IsCompact), typeof(bool), typeof(IconButton), false, propertyChanged: (b, _, _) => ((IconButton)b).Update());

    private readonly IconCanvas _icon = new() { WidthRequest = 26, HeightRequest = 26, HorizontalOptions = LayoutOptions.Center };
    private readonly Label _label = new() { FontSize = 13, HorizontalOptions = LayoutOptions.Center, HorizontalTextAlignment = TextAlignment.Center, LineBreakMode = LineBreakMode.WordWrap, InputTransparent = true };
    private readonly Button _button = new() { Padding = 0 };

    public IconButton()
    {
        MinimumHeightRequest = 52;
        MinimumWidthRequest = 52;
        _button.SetDynamicResource(StyleProperty, "Secondary");
        AutomationProperties.SetIsInAccessibleTree(_label, false);
        Add(_button);
        Add(new VerticalStackLayout { Spacing = 1, Margin = new Thickness(2, 6), VerticalOptions = LayoutOptions.Center, InputTransparent = true, Children = { _icon, _label } });
        _button.Clicked += (_, _) => Clicked?.Invoke(this, EventArgs.Empty);
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(IsEnabled))
            {
                _button.IsEnabled = IsEnabled;
                Opacity = IsEnabled ? 1 : 0.45;
            }
        };
    }

    public event EventHandler? Clicked;

    public Icon Icon
    {
        get => (Icon)GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public bool IsCompact
    {
        get => (bool)GetValue(IsCompactProperty);
        set => SetValue(IsCompactProperty, value);
    }

    /// <summary>The icon also names the button for tests, and is chosen only once.</summary>
    private void SetIcon(Icon icon)
    {
        _icon.Show(icon);
        _button.AutomationId = "button-" + icon;
    }

    private void Update()
    {
        _label.Text = Text;
        _label.IsVisible = !IsCompact;
        if (IsCompact)
        {
            VerticalOptions = LayoutOptions.Center;
        }

        SemanticProperties.SetDescription(_button, Text);
    }

    private sealed class IconCanvas : SceneCanvas
    {
        private Icon _icon;

        public IconCanvas() => InputTransparent = true;

        public void Show(Icon icon)
        {
            _icon = icon;
            InvalidateSurface();
        }

        protected override void OnHandlerChanged()
        {
            base.OnHandlerChanged();
            if (Application.Current is { } app)
            {
                app.RequestedThemeChanged -= OnThemeChanged;
                if (Handler is not null)
                {
                    app.RequestedThemeChanged += OnThemeChanged;
                }
            }
        }

        protected override bool Draw(SKCanvas canvas, float width, float height)
        {
            var color = (Theme.IsDark ? Theme.Dark : Theme.Light).Text;
            using var line = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 2.4f, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round, Color = new SKColor((byte)(color.Red * 255), (byte)(color.Green * 255), (byte)(color.Blue * 255)) };
            canvas.Scale(width / 24, height / 24);
            switch (_icon)
            {
                case Icon.Back:
                    Lines(canvas, line, (14.5f, 5), (7.5f, 12), (14.5f, 19));
                    break;
                case Icon.Redo:
                case Icon.Undo:
                    if (_icon == Icon.Redo)
                    {
                        canvas.Scale(-1, 1, 12, 12);
                    }

                    canvas.DrawArc(new SKRect(6, 8, 20, 20), -90, 180, false, line);
                    canvas.DrawLine(13, 8, 4.5f, 8, line);
                    Lines(canvas, line, (8.5f, 4), (4.5f, 8), (8.5f, 12));
                    break;
                case Icon.Restart:
                    canvas.DrawArc(new SKRect(4.5f, 4.5f, 19.5f, 19.5f), -30, 300, false, line);
                    Lines(canvas, line, (19.5f, 3.5f), (18.6f, 8.4f), (13.8f, 7.6f));
                    break;
                case Icon.Hint:
                    canvas.DrawArc(new SKRect(6, 3, 18, 15), 130, 280, false, line);
                    canvas.DrawLine(9, 17.5f, 15, 17.5f, line);
                    canvas.DrawLine(10.5f, 21, 13.5f, 21, line);
                    break;
                case Icon.Help:
                    canvas.DrawArc(new SKRect(8, 4, 16, 12), 180, 240, false, line);
                    canvas.DrawLine(13.6f, 11.7f, 12, 14.5f, line);
                    canvas.DrawLine(12, 19.4f, 12, 19.5f, line);
                    break;
            }

            return false;
        }

        private static void Lines(SKCanvas canvas, SKPaint paint, params ReadOnlySpan<(float X, float Y)> points)
        {
            for (var i = 1; i < points.Length; i++)
            {
                canvas.DrawLine(points[i - 1].X, points[i - 1].Y, points[i].X, points[i].Y, paint);
            }
        }

        private void OnThemeChanged(object? sender, AppThemeChangedEventArgs e) => InvalidateSurface();
    }
}
