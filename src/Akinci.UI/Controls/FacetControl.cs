using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace Akinci.UI.Controls;

/// <summary>
/// Parça şeridi, bağlantı sütunları ve hız grafiğinin ortak renkleri. Değerleri Styles/Controls.axaml verir.
/// </summary>
public abstract class FacetControl : Control
{
    /// <summary>Devralınan parçanın altın renkte parladığı süre.</summary>
    private const double GlowMilliseconds = 900;

    public static readonly StyledProperty<IBrush?> FillProperty = AvaloniaProperty.Register<FacetControl, IBrush?>(nameof(Fill));
    public static readonly StyledProperty<IBrush?> FillHighProperty = AvaloniaProperty.Register<FacetControl, IBrush?>(nameof(FillHigh));
    public static readonly StyledProperty<IBrush?> TrackProperty = AvaloniaProperty.Register<FacetControl, IBrush?>(nameof(Track));
    public static readonly StyledProperty<IBrush?> GlowProperty = AvaloniaProperty.Register<FacetControl, IBrush?>(nameof(Glow));

    static FacetControl()
    {
        AffectsRender<FacetControl>(FillProperty, FillHighProperty, TrackProperty, GlowProperty);
    }

    public IBrush? Fill { get => GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public IBrush? FillHigh { get => GetValue(FillHighProperty); set => SetValue(FillHighProperty, value); }
    public IBrush? Track { get => GetValue(TrackProperty); set => SetValue(TrackProperty, value); }
    public IBrush? Glow { get => GetValue(GlowProperty); set => SetValue(GlowProperty, value); }

    /// <summary>Zemini çizer; parça az önce devralındıysa üstüne sönen altın rengi ekler.</summary>
    protected void DrawTrack(DrawingContext context, Rect box, long? takenAt)
    {
        Facet.Box(context, Track, box);
        if (takenAt is not { } since) return;

        double left = 1 - (Environment.TickCount64 - since) / GlowMilliseconds;
        if (left <= 0) return;

        using (context.PushOpacity(Math.Min(1, left)))
        {
            Facet.Box(context, Glow, box);
        }

        Dispatcher.UIThread.Post(InvalidateVisual, DispatcherPriority.Background);
    }
}
