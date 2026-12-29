using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace Akinci.UI.Controls;

/// <summary>
/// 24 birimlik ızgarada çizilmiş simgeyi yazının renginde gösterir.
/// PathIcon yalnızca içi dolu şekil çizebildiği için çizgi simgelerde bu denetim kullanılır.
/// </summary>
public sealed class LineIcon : Control
{
    public static readonly StyledProperty<Geometry?> DataProperty = AvaloniaProperty.Register<LineIcon, Geometry?>(nameof(Data));
    public static readonly StyledProperty<bool> IsFilledProperty = AvaloniaProperty.Register<LineIcon, bool>(nameof(IsFilled));

    static LineIcon()
    {
        AffectsRender<LineIcon>(DataProperty, IsFilledProperty, TextElement.ForegroundProperty);
        WidthProperty.OverrideDefaultValue<LineIcon>(18);
        HeightProperty.OverrideDefaultValue<LineIcon>(18);
    }

    public Geometry? Data { get => GetValue(DataProperty); set => SetValue(DataProperty, value); }
    public bool IsFilled { get => GetValue(IsFilledProperty); set => SetValue(IsFilledProperty, value); }

    public override void Render(DrawingContext context)
    {
        if (Data == null) return;

        var brush = TextElement.GetForeground(this);
        using (context.PushTransform(Matrix.CreateScale(Bounds.Width / 24, Bounds.Height / 24)))
        {
            context.DrawGeometry(
                IsFilled ? brush : null,
                IsFilled ? null : new Pen(brush, 1.7, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round),
                Data);
        }
    }
}
