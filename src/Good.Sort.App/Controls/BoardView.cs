using Good.Sort.App.Infrastructure;
using Good.Sort.App.Services;
using Good.Sort.Core;
using Good.Sort.Rendering;
using SkiaSharp;
using SkiaSharp.Views.Maui;

namespace Good.Sort.App.Controls;

/// <summary>
/// The board for playing: a canvas for eyes and fingers and, at exactly the same places, real buttons for screen readers and
/// the keyboard. Both lead to the same choice, and the page decides what happens with it.
/// </summary>
public sealed class BoardView : Grid
{
    private readonly Canvas _canvas;
    private readonly AbsoluteLayout _buttons = [];

    public BoardView()
    {
        Scene = new BoardScene(SortGame.Current.Art);
        _canvas = new Canvas(this);
        // The canvas lies above and takes every touch. The buttons below still get the focus and spoken commands.
        Add(_buttons);
        Add(_canvas);
    }

    public static BoardWords Words => new(S.WordColor, S.WordShape, S.WordSpare);

    public BoardScene Scene { get; }

    /// <summary>False while an action is being saved or the puzzle is solved.</summary>
    public bool AcceptsInput { get; set; } = true;

    public bool DragEnabled { get; set; } = true;

    /// <summary>The player chose, dropped or put down something.</summary>
    public event Action<TapResult>? Chosen;

    public void Show(GameSession session, Move? move, bool backwards)
    {
        ArgumentNullException.ThrowIfNull(session);
        Scene.Show(session.Rules, session.Board, move, backwards, SceneCanvas.Now);
        Redraw();
    }

    public void ShowHint(Move move)
    {
        ArgumentNullException.ThrowIfNull(move);
        Scene.Cancel();
        Scene.Hint = move;
        Scene.Reveal(new BoardSpot(Scene.Rules!.IndexOf(move.From), move.Index));
        Redraw();
    }

    public bool Cancel()
    {
        var any = Scene.Cancel();
        Redraw();
        return any;
    }

    public void Shake(int container)
    {
        Scene.Shake(container, SceneCanvas.Now);
        _canvas.InvalidateSurface();
    }

    public void Redraw()
    {
        _canvas.InvalidateSurface();
        UpdateButtons();
    }

    private void Choose(BoardSpot spot)
    {
        if (AcceptsInput)
        {
            var result = Scene.Choose(spot);
            Redraw();
            Chosen?.Invoke(result);
        }
    }

    /// <summary>
    /// Every place keeps its own button and name for as long as it exists, in reading order. So the focus stays where it was
    /// after a move.
    /// </summary>
    private void UpdateButtons()
    {
        var nodes = Scene.Nodes();
        var ids = nodes.Select(n => IdOf(n.Spot)).ToList();
        for (var i = _buttons.Count - 1; i >= 0; i--)
        {
            if (!ids.Contains(((Button)_buttons[i]).AutomationId))
            {
                _buttons.RemoveAt(i);
            }
        }

        for (var i = 0; i < nodes.Count; i++)
        {
            if (i == _buttons.Count || ((Button)_buttons[i]).AutomationId != ids[i])
            {
                var created = new Button { BackgroundColor = Colors.Transparent, BorderWidth = 0, Padding = 0, MinimumHeightRequest = 0, MinimumWidthRequest = 0, AutomationId = ids[i] };
                created.Clicked += (_, _) => Choose((BoardSpot)created.CommandParameter);
                created.Focused += (_, _) => SetFocus((BoardSpot)created.CommandParameter);
                created.Unfocused += (_, _) => SetFocus(null);
                _buttons.Insert(i, created);
            }

            var (button, node) = ((Button)_buttons[i], nodes[i]);
            button.CommandParameter = node.Spot;
            var description = Text.Describe(Scene, node.Spot);
            if (SemanticProperties.GetDescription(button) != description)
            {
                SemanticProperties.SetDescription(button, description);
            }

            var bounds = new Rect(node.Bounds.Left, node.Bounds.Top, node.Bounds.Width, node.Bounds.Height);
            if (AbsoluteLayout.GetLayoutBounds(button) != bounds)
            {
                AbsoluteLayout.SetLayoutBounds(button, bounds);
            }

            if (button.IsFocused)
            {
                Scene.Focus = node.Spot;
            }
        }
    }

    /// <summary>In stacks only the top moves, so the container stands for it.</summary>
    private string IdOf(BoardSpot spot) => spot.Index < 0 || !Scene.Rules!.AnyItemMoves ? $"container-{spot.Container}" : $"item-{spot.Container}-{spot.Index}";

    private void SetFocus(BoardSpot? spot)
    {
        Scene.Focus = spot;
        if (spot is { } place)
        {
            var before = Scene.Scroll;
            Scene.Reveal(place);
            if (Scene.Scroll != before)
            {
                UpdateButtons();
            }
        }

        _canvas.InvalidateSurface();
    }

    private sealed class Canvas : SceneCanvas
    {
        private const float Threshold = 8;
        private readonly BoardView _view;
        private long? _finger;
        private SKPoint _start;
        private SKPoint _last;
        private Gesture _gesture;

        public Canvas(BoardView view)
        {
            _view = view;
            EnableTouchEvents = true;
            Touch += OnTouch;
        }

        private enum Gesture
        {
            Undecided,
            Drag,
            Scroll,
            Nothing,
        }

        protected override bool Draw(SKCanvas canvas, float width, float height)
        {
            var scene = _view.Scene;
            var game = SortGame.Current;
            scene.Dark = Theme.IsDark;
            scene.ReduceMotion = game.ReduceMotion;
            scene.Large = game.Settings.LittleHands;
            scene.Words = Words;
            if (scene.Resize(width, height))
            {
                // Rotating or resizing ends any gesture; the item stays where it was.
                _finger = null;
                Dispatcher.Dispatch(() =>
                {
                    _view.UpdateButtons();
                    _view.Chosen?.Invoke(new TapResult(TapKind.Canceled));
                });
            }

            return scene.Render(canvas, width, height, Now);
        }

        private void OnTouch(object? sender, SKTouchEventArgs e)
        {
            e.Handled = true;
            if (Width <= 0 || CanvasSize.Width <= 0)
            {
                return;
            }

            var density = CanvasSize.Width / (float)Width;
            var point = new SKPoint(e.Location.X / density, e.Location.Y / density);
            var scene = _view.Scene;
            switch (e.ActionType)
            {
                case SKTouchAction.Pressed when _finger is null && e.MouseButton is SKMouseButton.Left or SKMouseButton.Unknown:
                    _finger = e.Id;
                    _start = _last = point;
                    _gesture = Gesture.Undecided;
                    break;
                case SKTouchAction.Moved when _finger == e.Id:
                    if (_gesture == Gesture.Undecided && SKPoint.Distance(point, _start) >= Threshold)
                    {
                        // On a piece it is a drag, elsewhere it scrolls.
                        _gesture = _view.DragEnabled && _view.AcceptsInput && scene.BeginDrag(_start) ? Gesture.Drag : scene.CanScroll ? Gesture.Scroll : Gesture.Nothing;
                        if (_gesture == Gesture.Drag)
                        {
                            _view.Chosen?.Invoke(new TapResult(TapKind.Selected));
                        }
                    }

                    if (_gesture == Gesture.Drag)
                    {
                        scene.MoveDrag(point);
                        InvalidateSurface();
                    }
                    else if (_gesture == Gesture.Scroll)
                    {
                        scene.ScrollBy(_last.Y - point.Y);
                        InvalidateSurface();
                    }

                    _last = point;
                    break;
                case SKTouchAction.Released when _finger == e.Id:
                    _finger = null;
                    if (_gesture == Gesture.Undecided)
                    {
                        if (_view.AcceptsInput)
                        {
                            Report(scene.Tap(point));
                        }
                    }
                    else if (_gesture == Gesture.Drag)
                    {
                        Report(scene.EndDrag(point));
                    }
                    else
                    {
                        _view.UpdateButtons();
                    }

                    break;
                case SKTouchAction.Cancelled when _finger == e.Id:
                    _finger = null;
                    if (_gesture == Gesture.Drag)
                    {
                        scene.Cancel();
                        Report(new TapResult(TapKind.Canceled));
                    }

                    break;
                case SKTouchAction.WheelChanged:
                    scene.ScrollBy(-e.WheelDelta / 2f);
                    _view.Redraw();
                    break;
            }
        }

        private void Report(TapResult result)
        {
            _view.Redraw();
            _view.Chosen?.Invoke(result);
        }
    }
}
