using Avalonia;
using Avalonia.Media;

namespace Akinci.UI.Controls;

/// <summary>
/// Logodaki eğik, iki tonlu yüzeyleri çizen ortak yardımcı.
/// Bir kutu köşegeninden ikiye ayrılır: üst sol yarı açık, alt sağ yarı koyu tondur.
/// </summary>
internal static class Facet
{
    /// <summary>14 derecelik eğim.</summary>
    public static readonly double Slope = Math.Tan(14 * Math.PI / 180);

    /// <summary>Eğik bir kutunun iki yanda taştığı pay.</summary>
    public static double Overhang(double height) => height / 2 * Slope;

    public static void Box(DrawingContext context, IBrush? brush, Rect box) =>
        Polygon(context, brush, box, box.TopLeft, box.TopRight, box.BottomRight, box.BottomLeft);

    /// <summary>Kutuyu soldan sağa <paramref name="fraction"/> kadar doldurur.</summary>
    public static void FillAcross(DrawingContext context, IBrush? high, IBrush? low, Rect box, double fraction)
    {
        double part = Math.Clamp(fraction, 0, 1);
        if (part <= 0) return;

        double right = box.Left + box.Width * part;
        double split = box.Bottom - box.Height * part;
        Box(context, low, box.WithWidth(box.Width * part));
        Polygon(context, high, box, box.TopLeft, new Point(right, box.Top), new Point(right, split), box.BottomLeft);
    }

    /// <summary>Kutuyu yukarıdan aşağıya <paramref name="fraction"/> kadar doldurur.</summary>
    public static void FillDown(DrawingContext context, IBrush? high, IBrush? low, Rect box, double fraction)
    {
        double part = Math.Clamp(fraction, 0, 1);
        if (part <= 0) return;

        double bottom = box.Top + box.Height * part;
        double split = box.Right - box.Width * part;

        // Eğim kutunun tamamına göre hesaplanır, yoksa dolgu ilerledikçe sağa sola kayar
        Polygon(context, low, box, box.TopLeft, box.TopRight, new Point(box.Right, bottom), new Point(box.Left, bottom));
        Polygon(context, high, box, box.TopLeft, box.TopRight, new Point(split, bottom), new Point(box.Left, bottom));
    }

    public static void Polygon(DrawingContext context, IBrush? brush, Rect slantBox, params ReadOnlySpan<Point> points)
    {
        if (brush == null) return;

        double middle = slantBox.Center.Y;
        var geometry = new StreamGeometry();
        using (var path = geometry.Open())
        {
            for (int i = 0; i < points.Length; i++)
            {
                var point = new Point(points[i].X + (middle - points[i].Y) * Slope, points[i].Y);
                if (i == 0) path.BeginFigure(point, isFilled: true);
                else path.LineTo(point);
            }

            path.EndFigure(isClosed: true);
        }

        context.DrawGeometry(brush, null, geometry);
    }
}
