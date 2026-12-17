namespace LzsCover.App.Controls;

using System.Globalization;
using System.Windows;
using System.Windows.Media;
using LzsCover.App.Models;

/// <summary>Draws the branch-and-bound tree: branches, pruned leaves and the best path.</summary>
public sealed class SearchTreeView : FrameworkElement
{
    private const double NodeRadius = 14;
    private const double LevelWidth = 132;
    private const double RowHeight = 34;

    private static readonly Typeface MonoBold = new(
        new FontFamily("pack://application:,,,/Assets/Fonts/#Lato"),
        FontStyles.Normal,
        FontWeights.SemiBold,
        FontStretches.Normal);

    private static readonly Typeface Mono = new(
        new FontFamily("pack://application:,,,/Assets/Fonts/#Lato"),
        FontStyles.Normal,
        FontWeights.Normal,
        FontStretches.Normal);

    public static readonly DependencyProperty ModelProperty = DependencyProperty.Register(
        nameof(Model),
        typeof(SearchTreeModel),
        typeof(SearchTreeView),
        new FrameworkPropertyMetadata(
            null,
            FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public SearchTreeModel? Model
    {
        get => (SearchTreeModel?)GetValue(ModelProperty);
        set => SetValue(ModelProperty, value);
    }

    public static readonly DependencyProperty VisibleCountProperty = DependencyProperty.Register(
        nameof(VisibleCount),
        typeof(int),
        typeof(SearchTreeView),
        new FrameworkPropertyMetadata(int.MaxValue, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty HighlightedNodeIdProperty = DependencyProperty.Register(
        nameof(HighlightedNodeId),
        typeof(int),
        typeof(SearchTreeView),
        new FrameworkPropertyMetadata(-1, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Number of nodes revealed by the animation; later nodes stay hidden.</summary>
    public int VisibleCount
    {
        get => (int)GetValue(VisibleCountProperty);
        set => SetValue(VisibleCountProperty, value);
    }

    /// <summary>Node emphasised during the walk, or -1.</summary>
    public int HighlightedNodeId
    {
        get => (int)GetValue(HighlightedNodeIdProperty);
        set => SetValue(HighlightedNodeIdProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        SearchTreeModel? model = Model;
        if (model is null || model.Nodes.Count == 0)
        {
            return new Size(0, 0);
        }

        (double width, double height) = MeasureTree(model);
        return new Size(width, height);
    }

    protected override void OnRender(DrawingContext dc)
    {
        SearchTreeModel? model = Model;
        if (model is null || model.Nodes.Count == 0)
        {
            return;
        }

        Brush ink = Theme("TreeTextBrush", "#11161A");
        Brush muted = Theme("TreeMutedBrush", "#5D6A73");
        Brush line = Theme("TreeStrokeBrush", "#B9C4CB");
        Brush prunedFill = Theme("TreePrunedFillBrush", "#F3F4F5");
        Brush prunedStroke = Theme("TreeStrokeBrush", "#B9C4CB");
        Brush bestFill = Theme("TreeBestFillBrush", "#FBF0DC");
        Brush bestStroke = Theme("TreeBestStrokeBrush", "#F0A93B");
        Brush normalFill = Theme("TreeFillBrush", "#FFFFFF");
        Brush danger = Theme("DangerBrush", "#D9483F");
        Brush bestText = Theme("TreeBestTextBrush", "#FFFFFF");
        Brush accent = Theme("AmberBrush", "#C0392B");

        Dictionary<int, Point> positions = Layout(model);
        var order = new Dictionary<int, int>();
        for (int i = 0; i < model.Nodes.Count; i++)
        {
            order[model.Nodes[i].Id] = i;
        }

        int visible = Math.Clamp(VisibleCount, 0, model.Nodes.Count);

        foreach ((SearchTreeNode parent, SearchTreeNode child) in model.Edges)
        {
            if (order[parent.Id] >= visible || order[child.Id] >= visible)
            {
                continue;
            }
            Point from = positions[parent.Id];
            Point to = positions[child.Id];
            double elbowY = to.Y - NodeRadius - 8;

            var geometry = new StreamGeometry();
            using (StreamGeometryContext context = geometry.Open())
            {
                context.BeginFigure(new Point(from.X, from.Y + NodeRadius), false, false);
                context.LineTo(new Point(from.X, elbowY), true, false);
                context.LineTo(new Point(to.X, elbowY), true, false);
                context.LineTo(new Point(to.X, to.Y - NodeRadius), true, false);
            }

            geometry.Freeze();
            var pen = new Pen(child.OnBestPath ? bestStroke : child.Pruned ? prunedStroke : line, child.OnBestPath ? 1.8 : 1.2);
            if (child.Pruned)
            {
                pen.DashStyle = DashStyles.Dash;
            }

            dc.DrawGeometry(null, pen, geometry);
        }

        for (int index = 0; index < visible; index++)
        {
            SearchTreeNode node = model.Nodes[index];
            Point center = positions[node.Id];
            Brush fill = node.OnBestPath ? bestFill : node.Pruned ? prunedFill : normalFill;
            Brush stroke = node.OnBestPath ? bestStroke : node.Pruned ? prunedStroke : line;
            var pen = new Pen(stroke, node.OnBestPath ? 2 : 1.2);

            dc.DrawEllipse(fill, pen, center, NodeRadius, NodeRadius);
            DrawText(dc, node.Label, center.X, center.Y, node.OnBestPath ? bestText : ink, 11, MonoBold);

            if (node.Pruned && !node.OnBestPath)
            {
                var cross = new Pen(danger, 1.4);
                dc.DrawLine(cross, new Point(center.X - 5, center.Y - 5), new Point(center.X + 5, center.Y + 5));
                dc.DrawLine(cross, new Point(center.X + 5, center.Y - 5), new Point(center.X - 5, center.Y + 5));
            }

            string head = node.IsRoot ? "СТАРТ" : $"СТР {node.Row + 1}";
            int branchColumn = node.IsRoot ? node.Column : node.BranchColumn;
            if (branchColumn >= 0)
            {
                head += $" · СТЛ {branchColumn + 1}";
            }

            head += $" · НО {node.LowerBound}";

            int pathSize = node.Depth + node.LowerBound;
            string note = node.Pruned
                ? $"не подходит: выбрано {node.Depth} + НО {node.LowerBound} = {pathSize}, не меньше лучшего {node.BestSize}"
                : node.IsLeaf && node.OnBestPath
                    ? "лучшее решение"
                    : node.IsLeaf
                        ? "покрытие полное"
                        : string.Empty;

            DrawTextLeft(dc, head, center.X + NodeRadius + 6, center.Y - 7, ink, 9, MonoBold);
            if (note.Length > 0)
            {
                Brush noteBrush = node.Pruned ? danger : node.OnBestPath ? bestStroke : muted;
                DrawTextLeft(dc, note, center.X + NodeRadius + 6, center.Y + 6, noteBrush, 8.5, Mono);
            }

            if (node.Id == HighlightedNodeId)
            {
                dc.DrawEllipse(null, new Pen(accent, 2.2), center, NodeRadius + 4, NodeRadius + 4);
            }
        }
    }

    private static (double Width, double Height) MeasureTree(SearchTreeModel model)
    {
        int maxDepth = 0;
        foreach (SearchTreeNode node in model.Nodes)
        {
            maxDepth = Math.Max(maxDepth, node.Depth);
        }

        return (300 + ((maxDepth + 1) * LevelWidth), 36 + (model.Nodes.Count * RowHeight));
    }

    private static Dictionary<int, Point> Layout(SearchTreeModel model)
    {
        var positions = new Dictionary<int, Point>();
        for (int index = 0; index < model.Nodes.Count; index++)
        {
            SearchTreeNode node = model.Nodes[index];
            positions[node.Id] = new Point(44 + (node.Depth * LevelWidth), 20 + (index * RowHeight));
        }

        return positions;
    }

    private void DrawTextLeft(DrawingContext dc, string text, double x, double centerY, Brush brush, double size, Typeface face)
    {
        var formatted = new FormattedText(
            text,
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            face,
            size,
            brush,
            VisualTreeHelper.GetDpi(this).PixelsPerDip);

        dc.DrawText(formatted, new Point(x, centerY - (formatted.Height / 2)));
    }

    private void DrawText(DrawingContext dc, string text, double centerX, double centerY, Brush brush, double size, Typeface face)
    {
        var formatted = new FormattedText(
            text,
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            face,
            size,
            brush,
            VisualTreeHelper.GetDpi(this).PixelsPerDip);

        dc.DrawText(formatted, new Point(centerX - (formatted.Width / 2), centerY - (formatted.Height / 2)));
    }

    private static Brush Theme(string key, string fallback) =>
        Application.Current?.TryFindResource(key) as Brush ?? Frozen(fallback);

    private static Brush Frozen(string hex)
    {
        var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
        brush.Freeze();
        return brush;
    }
}
