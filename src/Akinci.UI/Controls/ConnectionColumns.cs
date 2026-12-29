using System.Globalization;
using Akinci.UI.ViewModels;
using Avalonia;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace Akinci.UI.Controls;

/// <summary>
/// Her bağlantıyı, üzerinde çalıştığı parçayı yukarıdan aşağı dolduran bir sütun olarak gösterir.
/// Yer yetiyorsa sütunun altına o bağlantının hızı (KB/sn) yazılır.
/// </summary>
public sealed class ConnectionColumns : FacetControl
{
    /// <summary>Bundan çok bağlantıda sayılar birbirine girer.</summary>
    public const int MaxLabels = 10;

    private const double Gap = 4, LabelHeight = 20;

    public static readonly StyledProperty<IReadOnlyList<ConnectionLane>?> LanesProperty =
        AvaloniaProperty.Register<ConnectionColumns, IReadOnlyList<ConnectionLane>?>(nameof(Lanes));

    public static readonly StyledProperty<bool> ShowSpeedsProperty =
        AvaloniaProperty.Register<ConnectionColumns, bool>(nameof(ShowSpeeds));

    public static readonly StyledProperty<IBrush?> LabelBrushProperty =
        AvaloniaProperty.Register<ConnectionColumns, IBrush?>(nameof(LabelBrush));

    static ConnectionColumns()
    {
        AffectsRender<ConnectionColumns>(LanesProperty, ShowSpeedsProperty, LabelBrushProperty);
    }

    public IReadOnlyList<ConnectionLane>? Lanes { get => GetValue(LanesProperty); set => SetValue(LanesProperty, value); }
    public bool ShowSpeeds { get => GetValue(ShowSpeedsProperty); set => SetValue(ShowSpeedsProperty, value); }
    public IBrush? LabelBrush { get => GetValue(LabelBrushProperty); set => SetValue(LabelBrushProperty, value); }

    public override void Render(DrawingContext context)
    {
        if (Lanes is not { Count: > 0 } lanes) return;

        double height = Bounds.Height - LabelHeight, margin = Facet.Overhang(height);
        double gap = lanes.Count > 16 ? 2 : Gap;
        double width = (Bounds.Width - 2 * margin - gap * (lanes.Count - 1)) / lanes.Count;
        if (width <= 0 || height <= 0) return;

        var typeface = new Typeface(TextElement.GetFontFamily(this), stretch: FontStretch.Condensed);
        for (int i = 0; i < lanes.Count; i++)
        {
            var lane = lanes[i];
            var box = new Rect(margin + i * (width + gap), 0, width, height);
            DrawTrack(context, box, lane.TakenAt);
            Facet.FillDown(context, FillHigh, Fill, box, lane.Filled);

            if (!ShowSpeeds || lanes.Count > MaxLabels) continue;

            var label = new FormattedText(
                Math.Round(lane.BytesPerSecond / 1024).ToString(CultureInfo.InvariantCulture),
                CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, 12, LabelBrush);

            // Sütunun eğik ayağının tam altına ortala
            context.DrawText(label, new Point(box.Center.X - margin - label.Width / 2, height + 4));
        }
    }
}
