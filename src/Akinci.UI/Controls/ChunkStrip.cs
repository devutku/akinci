using Akinci.UI.ViewModels;
using Avalonia;
using Avalonia.Media;

namespace Akinci.UI.Controls;

/// <summary>
/// Dosyanın tamamını yan yana parçalar olarak gösterir; her parça kendi içinde dolar.
/// </summary>
public sealed class ChunkStrip : FacetControl
{
    public static readonly StyledProperty<IReadOnlyList<ChunkSegment>?> SegmentsProperty =
        AvaloniaProperty.Register<ChunkStrip, IReadOnlyList<ChunkSegment>?>(nameof(Segments));

    /// <summary>Boyutu bilinmeyen indirmede kayan dolgunun yeri (0-1); boyut biliniyorsa null.</summary>
    public static readonly StyledProperty<double?> SweepProperty =
        AvaloniaProperty.Register<ChunkStrip, double?>(nameof(Sweep));

    static ChunkStrip()
    {
        AffectsRender<ChunkStrip>(SegmentsProperty, SweepProperty);
    }

    public IReadOnlyList<ChunkSegment>? Segments { get => GetValue(SegmentsProperty); set => SetValue(SegmentsProperty, value); }
    public double? Sweep { get => GetValue(SweepProperty); set => SetValue(SweepProperty, value); }

    public override void Render(DrawingContext context)
    {
        double height = Bounds.Height, margin = Facet.Overhang(height), width = Bounds.Width - 2 * margin;
        if (width <= 0 || height <= 0) return;

        if (Sweep is { } position)
        {
            const double share = 0.22;
            var all = new Rect(margin, 0, width, height);
            DrawTrack(context, all, null);
            Facet.FillAcross(context, FillHigh, Fill,
                new Rect(margin + width * (1 - share) * Math.Clamp(position, 0, 1), 0, width * share, height), 1);
            return;
        }

        if (Segments is not { Count: > 0 } segments) return;

        double total = segments.Sum(s => s.Length);
        double gap = width > segments.Count * 8 ? 2 : 0.5;
        double usable = width - gap * (segments.Count - 1);
        if (total <= 0 || usable <= 0) return;

        double x = margin;
        foreach (var segment in segments)
        {
            var box = new Rect(x, 0, usable * segment.Length / total, height);
            DrawTrack(context, box, segment.TakenAt);
            Facet.FillAcross(context, FillHigh, Fill, box, segment.Filled);
            x += box.Width + gap;
        }
    }
}
