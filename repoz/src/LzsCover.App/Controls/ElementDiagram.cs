using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace LzsCover.App.Controls;

public enum DiagramKind
{
    Upper,
    Lower,
    UpperExtra,
    LowerExtra,
}

/// <summary>Small schematic of a logic element: box, hatch, inputs and outputs.</summary>
public sealed class ElementDiagram : FrameworkElement
{
    public static readonly DependencyProperty KindProperty = DependencyProperty.Register(
        nameof(Kind),
        typeof(DiagramKind),
        typeof(ElementDiagram),
        new FrameworkPropertyMetadata(DiagramKind.Upper, FrameworkPropertyMetadataOptions.AffectsRender));

    public DiagramKind Kind
    {
        get => (DiagramKind)GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);

        double width = ActualWidth <= 0 ? 120 : ActualWidth;
        double height = ActualHeight <= 0 ? 96 : ActualHeight;
        double cx = width / 2;
        double cy = height / 2 + 2;

        Brush ink = Theme("FormulaInk", "#142033");
        Brush muted = Theme("FormulaInk", "#5E7089");
        Brush line = Theme("TreeStrokeBrush", "#B9C8DA");
        Brush accent = Theme("KaiBrush", "#1E4E9E");
        Brush fill = Theme("KaiSoftBrush", "#E8EFFA");

        var inkPen = new Pen(ink, 1.1);
        var accentPen = new Pen(accent, 1.2);
        var linePen = new Pen(line, 0.6);

        var box = new Rect(cx - 21, cy - 17, 42, 34);

        dc.DrawRectangle(fill, accentPen, box);

        dc.PushClip(new RectangleGeometry(box));
        for (double offset = -box.Height; offset < box.Width + box.Height; offset += 7)
        {
            dc.DrawLine(
                linePen,
                new Point(box.Left + offset, box.Top),
                new Point(box.Left + offset - box.Height, box.Bottom));
        }

        dc.Pop();

        dc.DrawRectangle(null, accentPen, box);

        string inner = Kind is DiagramKind.UpperExtra
            ? "n+1,i"
            : Kind is DiagramKind.LowerExtra
                ? "j,m+1"
                : "i,j";
        FormattedText innerText = Format(inner, ink, 8.5);
        var patch = new Rect(
            cx - innerText.Width / 2 - 3,
            cy - innerText.Height / 2 - 1,
            innerText.Width + 6,
            innerText.Height + 2);
        dc.DrawRectangle(fill, null, patch);
        dc.DrawText(innerText, new Point(cx - innerText.Width / 2, cy - innerText.Height / 2));

        switch (Kind)
        {
            case DiagramKind.Upper:
                Arrow(dc, inkPen, new Point(8, cy), new Point(box.Left, cy));
                Label(dc, "m_i", 0, cy - 19, ink, TextAlignment.Left);
                Arrow(dc, inkPen, new Point(cx, 8), new Point(cx, box.Top));
                Label(dc, "ξ_(j−1)", cx + 7, 2, ink, TextAlignment.Left);
                Arrow(dc, inkPen, new Point(cx, box.Bottom), new Point(cx, height - 4));
                Label(dc, "ξ_j", cx + 7, height - 18, ink, TextAlignment.Left);
                break;

            case DiagramKind.Lower:
                Arrow(dc, inkPen, new Point(8, cy), new Point(box.Left, cy));
                Label(dc, "φ_(i−1)", 0, cy - 19, ink, TextAlignment.Left);
                Arrow(dc, inkPen, new Point(box.Right, cy), new Point(width - 8, cy));
                LabelRight(dc, "φ_i", width - 2, cy - 17, ink);
                Arrow(dc, inkPen, new Point(cx, height - 4), new Point(cx, box.Bottom));
                Label(dc, "m_j", cx + 7, height - 18, ink, TextAlignment.Left);
                break;

            case DiagramKind.UpperExtra:
                Arrow(dc, inkPen, new Point(cx, 8), new Point(cx, box.Top));
                Label(dc, "y_(n+1,i)", cx + 7, 2, ink, TextAlignment.Left);
                Arrow(dc, inkPen, new Point(8, cy), new Point(box.Left, cy));
                Label(dc, "φ_(i−1)", 0, cy + 7, muted, TextAlignment.Left);
                Arrow(dc, inkPen, new Point(box.Right, cy), new Point(width - 8, cy));
                LabelRight(dc, "φ_i", width - 2, cy - 17, ink);
                Arrow(dc, inkPen, new Point(cx, box.Bottom), new Point(cx, height - 4));
                Label(dc, "ξ_(n+1)", cx + 7, height - 18, ink, TextAlignment.Left);
                break;

            case DiagramKind.LowerExtra:
                Arrow(dc, inkPen, new Point(cx, 8), new Point(cx, box.Top));
                Label(dc, "ξ_(j−1)", cx + 7, 2, ink, TextAlignment.Left);
                Arrow(dc, inkPen, new Point(8, cy), new Point(box.Left, cy));
                Label(dc, "y_(j,m+1)", 0, cy + 7, muted, TextAlignment.Left);
                Arrow(dc, inkPen, new Point(box.Right, cy), new Point(width - 8, cy));
                LabelRight(dc, "φ_(m+1)", width - 2, cy - 17, ink);
                Arrow(dc, inkPen, new Point(cx, box.Bottom), new Point(cx, height - 4));
                Label(dc, "ξ_j", cx + 7, height - 18, ink, TextAlignment.Left);
                break;
        }
    }

    private static void Arrow(DrawingContext dc, Pen pen, Point from, Point to)
    {
        dc.DrawLine(pen, from, to);

        Vector direction = to - from;
        if (direction.Length < 0.1)
        {
            return;
        }

        direction.Normalize();
        Vector normal = new(-direction.Y, direction.X);
        Point tip = to;
        Point left = to - direction * 6 + normal * 3;
        Point right = to - direction * 6 - normal * 3;

        var geometry = new StreamGeometry();
        using (StreamGeometryContext context = geometry.Open())
        {
            context.BeginFigure(tip, true, true);
            context.LineTo(left, true, false);
            context.LineTo(right, true, false);
        }

        geometry.Freeze();
        dc.DrawGeometry(pen.Brush, null, geometry);
    }

    private void DrawText(
        DrawingContext dc,
        string text,
        double x,
        double y,
        Brush brush,
        double size,
        TextAlignment alignment)
    {
        FormattedText formatted = Format(text, brush, size);
        double left = alignment == TextAlignment.Center ? x - formatted.Width / 2 : x;
        dc.DrawText(formatted, new Point(left, y - formatted.Height / 2));
    }

    private void LabelRight(DrawingContext dc, string text, double right, double y, Brush brush)
    {
        Label(dc, text, right, y, brush, TextAlignment.Right);
    }

    private void Label(DrawingContext dc, string text, double x, double y, Brush brush, TextAlignment alignment)
    {
        var parts = text.Split('_', 2);
        var symbol = Format(parts[0], brush, 10);
        var index = Format(parts.Length == 2 ? parts[1].Trim('(', ')') : "", brush, 8);
        double width = symbol.Width + index.Width;
        double left = x - (alignment == TextAlignment.Right ? width : alignment == TextAlignment.Center ? width / 2 : 0);
        dc.DrawText(symbol, new Point(left, y));
        dc.DrawText(index, new Point(left + symbol.Width, y + 5));
    }

    private FormattedText Format(string text, Brush brush, double size) =>
        new(
            text,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            new Typeface(
                new FontFamily("pack://application:,,,/Assets/Fonts/#Lato"),
                FontStyles.Normal,
                FontWeights.Normal,
                FontStretches.Normal),
            size,
            brush,
            VisualTreeHelper.GetDpi(this).PixelsPerDip);

    private static Brush Theme(string key, string fallback) =>
        Application.Current?.TryFindResource(key) as Brush ?? Frozen(fallback);

    private static Brush Frozen(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}
