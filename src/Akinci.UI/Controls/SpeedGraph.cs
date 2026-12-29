using Akinci.UI.Localization;
using Akinci.UI.Services;
using Avalonia;
using Avalonia.Input;
using Avalonia.Media;

namespace Akinci.UI.Controls;

/// <summary>
/// Son bir dakikanın hızı. Fare üzerinde gezinince <see cref="Caption"/> o anın değerini söyler.
/// </summary>
public sealed class SpeedGraph : FacetControl
{
    /// <summary>Örnekler saniyede bir gelir, çizgide dört saniyede bir nokta kullanılır.</summary>
    private const int Seconds = 60, Step = 4;

    public static readonly StyledProperty<IReadOnlyList<double>?> SamplesProperty =
        AvaloniaProperty.Register<SpeedGraph, IReadOnlyList<double>?>(nameof(Samples));

    public static readonly StyledProperty<IBrush?> LineProperty =
        AvaloniaProperty.Register<SpeedGraph, IBrush?>(nameof(Line));

    public static readonly StyledProperty<IBrush?> CursorBrushProperty =
        AvaloniaProperty.Register<SpeedGraph, IBrush?>(nameof(CursorBrush));

    public static readonly DirectProperty<SpeedGraph, string> CaptionProperty =
        AvaloniaProperty.RegisterDirect<SpeedGraph, string>(nameof(Caption), o => o.Caption);

    private string _caption = "";
    private double? _hover;

    static SpeedGraph()
    {
        AffectsRender<SpeedGraph>(SamplesProperty, LineProperty, CursorBrushProperty);
        SamplesProperty.Changed.AddClassHandler<SpeedGraph>((graph, _) => graph.UpdateCaption());
    }

    public IReadOnlyList<double>? Samples { get => GetValue(SamplesProperty); set => SetValue(SamplesProperty, value); }
    public IBrush? Line { get => GetValue(LineProperty); set => SetValue(LineProperty, value); }
    public IBrush? CursorBrush { get => GetValue(CursorBrushProperty); set => SetValue(CursorBrushProperty, value); }
    public string Caption { get => _caption; private set => SetAndRaise(CaptionProperty, ref _caption, value); }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        _hover = e.GetPosition(this).X;
        UpdateCaption();
        InvalidateVisual();
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        _hover = null;
        UpdateCaption();
        InvalidateVisual();
    }

    /// <summary>Çizilecek noktalar: kaç saniye önce ve hangi hız, eskiden yeniye.</summary>
    private List<(int Ago, double Speed)> Points()
    {
        var points = new List<(int, double)>();
        int count = Math.Min(Samples?.Count ?? 0, Seconds + 1);
        for (int ago = 0; ago < count; ago += Step)
        {
            points.Add((ago, Samples![^(ago + 1)]));
        }

        points.Reverse();
        return points;
    }

    private double X(int ago) => Bounds.Width * (1 - (double)ago / Seconds);

    private (int Ago, double Speed)? Hovered(List<(int Ago, double Speed)> points) =>
        _hover is { } x && points.Count > 0 ? points.MinBy(p => Math.Abs(X(p.Ago) - x)) : null;

    private void UpdateCaption()
    {
        var points = Points();
        if (Hovered(points) is { } point)
        {
            Caption = point.Ago == 0
                ? Strings.GraphNow(DisplayFormat.Rate(point.Speed))
                : Strings.GraphSecondsAgo(point.Ago, DisplayFormat.Rate(point.Speed));
        }
        else
        {
            Caption = points.Count == 0
                ? Strings.GraphLastMinute
                : Strings.GraphLastMinutePeak(DisplayFormat.Rate(Samples!.Max()));
        }
    }

    public override void Render(DrawingContext context)
    {
        double width = Bounds.Width, height = Bounds.Height;
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size)); // fare her yerde yakalansın
        context.FillRectangle(Track ?? Brushes.Transparent, new Rect(0, height - 1, width, 1));

        var points = Points();
        if (points.Count < 2) return;

        double top = Math.Max(1, Samples!.Max()) * 1.12;
        Point At((int Ago, double Speed) p) => new(X(p.Ago), height - 1 - p.Speed / top * (height - 3));

        for (int i = 1; i < points.Count; i++)
        {
            Point a = At(points[i - 1]), b = At(points[i]);
            Point aFoot = new(a.X, height - 1), bFoot = new(b.X, height - 1);
            Triangle(context, 0.42, aFoot, a, b);
            Triangle(context, 0.24, aFoot, b, bFoot);
        }

        var line = new StreamGeometry();
        using (var path = line.Open())
        {
            path.BeginFigure(At(points[0]), isFilled: false);
            foreach (var point in points.Skip(1)) path.LineTo(At(point));
            path.EndFigure(isClosed: false);
        }

        context.DrawGeometry(null, new Pen(Line, 2, lineJoin: PenLineJoin.Round), line);

        if (Hovered(points) is { } hovered)
        {
            context.DrawLine(new Pen(CursorBrush), new Point(X(hovered.Ago), 0), new Point(X(hovered.Ago), height));
        }
    }

    private void Triangle(DrawingContext context, double opacity, Point a, Point b, Point c)
    {
        var geometry = new StreamGeometry();
        using (var path = geometry.Open())
        {
            path.BeginFigure(a, isFilled: true);
            path.LineTo(b);
            path.LineTo(c);
            path.EndFigure(isClosed: true);
        }

        using (context.PushOpacity(opacity))
        {
            context.DrawGeometry(Fill, null, geometry);
        }
    }
}
