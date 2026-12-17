namespace LzsCover.App.Controls;

using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using LzsCover.App.Models;

/// <summary>Cell coordinates of a click on <see cref="MatrixGrid"/>.</summary>
public sealed class CellToggleEventArgs(int row, int column) : EventArgs
{
    public int Row { get; } = row;

    public int Column { get; } = column;
}

/// <summary>
/// Renders the editable matrix as an instrument panel: coordinate headers,
/// bit glyphs, a selected-row band and covered/empty column markers.
/// Custom-drawn so 32×64 cells stay fast and visually exact.
/// </summary>
public sealed class MatrixGrid : FrameworkElement
{
    private const double RowHeaderWidth = 34;
    private const double ColumnHeaderHeight = 26;
    private const double Padding = 8;

    private static Brush PanelBrush => (Brush)Application.Current.FindResource("MatrixDrawingPanelBrush");
    private static Brush GridBrush => (Brush)Application.Current.FindResource("MatrixDrawingGridBrush");
    private static Brush HeaderBrush => (Brush)Application.Current.FindResource("MatrixDrawingHeaderBrush");
    private static Brush BitOnBrush => (Brush)Application.Current.FindResource("MatrixDrawingBitOnBrush");
    private static Brush BitOffBrush => (Brush)Application.Current.FindResource("MatrixDrawingBitOffBrush");
    private static Brush CoveredBrush => (Brush)Application.Current.FindResource("MatrixDrawingCoveredBrush");
    private static Brush CoveredWashBrush => (Brush)Application.Current.FindResource("MatrixDrawingCoveredWashBrush");
    private static Brush SelectedWashBrush => (Brush)Application.Current.FindResource("MatrixDrawingSelectedWashBrush");
    private static Brush SelectedBarBrush => (Brush)Application.Current.FindResource("MatrixDrawingSelectedBarBrush");
    private static Brush DangerBrush => (Brush)Application.Current.FindResource("MatrixDrawingDangerBrush");
    private static Brush DangerWashBrush => (Brush)Application.Current.FindResource("MatrixDrawingDangerWashBrush");
    private static Brush HoverBrush => (Brush)Application.Current.FindResource("MatrixDrawingHoverBrush");
    private static Brush FlashWashBrush => (Brush)Application.Current.FindResource("MatrixDrawingFlashWashBrush");
    private static Brush ActiveWashBrush => (Brush)Application.Current.FindResource("MatrixDrawingActiveWashBrush");
    private static Brush MaskStripBrush => (Brush)Application.Current.FindResource("MatrixDrawingMaskStripBrush");
    private static Brush MaskLabelBrush => (Brush)Application.Current.FindResource("MatrixDrawingMaskLabelBrush");
    private static Brush MaskOnBrush => (Brush)Application.Current.FindResource("MatrixDrawingMaskOnBrush");
    private static Brush MaskOffBrush => (Brush)Application.Current.FindResource("MatrixDrawingMaskOffBrush");
    private static Brush ElementFillBrush => (Brush)Application.Current.FindResource("MatrixDrawingElementFillBrush");
    private static Brush ElementMaskedBrush => (Brush)Application.Current.FindResource("MatrixDrawingElementMaskedBrush");
    private static Brush ElementBorderBrush => (Brush)Application.Current.FindResource("MatrixDrawingElementBorderBrush");
    private static Brush ElementDimText => (Brush)Application.Current.FindResource("MatrixDrawingElementDimText");
    private static Brush StateBrush => (Brush)Application.Current.FindResource("MatrixDrawingStateBrush");
    private static Brush BitOffText => (Brush)Application.Current.FindResource("MatrixDrawingBitOffText");
    private static Brush InkBrush => (Brush)Application.Current.FindResource("MatrixDrawingInkBrush");

    private static readonly Typeface MonoFace = new(
        new FontFamily("pack://application:,,,/Assets/Fonts/#Lato"),
        FontStyles.Normal,
        FontWeights.Normal,
        FontStretches.Normal);

    private static readonly Typeface MonoBoldFace = new(
        new FontFamily("pack://application:,,,/Assets/Fonts/#Lato"),
        FontStyles.Normal,
        FontWeights.SemiBold,
        FontStretches.Normal);

    private int _hoverRow = -1;
    private int _hoverColumn = -1;
    private int _focusRow;
    private int _focusColumn;

    public MatrixGrid()
    {
        SnapsToDevicePixels = true;
        UseLayoutRounding = true;
        Focusable = true;
    }

    public static readonly DependencyProperty MatrixProperty = DependencyProperty.Register(
        nameof(Matrix),
        typeof(MatrixModel),
        typeof(MatrixGrid),
        new FrameworkPropertyMetadata(
            null,
            FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender,
            OnMatrixChanged));

    public static readonly DependencyProperty SelectedRowsMaskProperty = DependencyProperty.Register(
        nameof(SelectedRowsMask),
        typeof(ulong),
        typeof(MatrixGrid),
        new FrameworkPropertyMetadata(0UL, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CellSizeProperty = DependencyProperty.Register(
        nameof(CellSize),
        typeof(double),
        typeof(MatrixGrid),
        new FrameworkPropertyMetadata(
            28.0,
            FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender,
            null,
            CoerceCellSize));

    public double CellSize
    {
        get => (double)GetValue(CellSizeProperty);
        set => SetValue(CellSizeProperty, value);
    }

    public static readonly DependencyProperty ActiveColumnProperty = DependencyProperty.Register(
        nameof(ActiveColumn),
        typeof(int),
        typeof(MatrixGrid),
        new FrameworkPropertyMetadata(-1, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CandidateRowsMaskProperty = DependencyProperty.Register(
        nameof(CandidateRowsMask),
        typeof(ulong),
        typeof(MatrixGrid),
        new FrameworkPropertyMetadata(0UL, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FlashColumnsMaskProperty = DependencyProperty.Register(
        nameof(FlashColumnsMask),
        typeof(ulong),
        typeof(MatrixGrid),
        new FrameworkPropertyMetadata(0UL, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SchematicModeProperty = DependencyProperty.Register(
        nameof(SchematicMode),
        typeof(bool),
        typeof(MatrixGrid),
        new FrameworkPropertyMetadata(
            false,
            FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Column under consideration during the demonstration, or -1.</summary>
    public int ActiveColumn
    {
        get => (int)GetValue(ActiveColumnProperty);
        set => SetValue(ActiveColumnProperty, value);
    }

    /// <summary>Rows that cover the active column (candidates of the current step).</summary>
    public ulong CandidateRowsMask
    {
        get => (ulong)GetValue(CandidateRowsMaskProperty);
        set => SetValue(CandidateRowsMaskProperty, value);
    }

    /// <summary>Columns just covered by the chosen row; drawn as a short highlight.</summary>
    public ulong FlashColumnsMask
    {
        get => (ulong)GetValue(FlashColumnsMaskProperty);
        set => SetValue(FlashColumnsMaskProperty, value);
    }

    /// <summary>Draws the LZS-style schematic: element states plus MX/MY masks.</summary>
    public bool SchematicMode
    {
        get => (bool)GetValue(SchematicModeProperty);
        set => SetValue(SchematicModeProperty, value);
    }

    private double MxStripHeight => SchematicMode ? 24 : 0;

    private double MyStripWidth => SchematicMode ? 24 : 0;

    public event EventHandler<CellToggleEventArgs>? CellToggled;

    public MatrixModel? Matrix
    {
        get => (MatrixModel?)GetValue(MatrixProperty);
        set => SetValue(MatrixProperty, value);
    }

    public ulong SelectedRowsMask
    {
        get => (ulong)GetValue(SelectedRowsMaskProperty);
        set => SetValue(SelectedRowsMaskProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        MatrixModel? matrix = Matrix;
        if (matrix is null || matrix.Rows == 0 || matrix.Columns == 0)
        {
            return new Size(Padding * 2, Padding * 2);
        }

        return new Size(
            (Padding * 2) + MyStripWidth + RowHeaderWidth + (matrix.Columns * CellSize),
            (Padding * 2) + MxStripHeight + ColumnHeaderHeight + (matrix.Rows * CellSize));
    }

    protected override void OnRender(DrawingContext dc)
    {
        var bounds = new Rect(RenderSize);
        dc.DrawRectangle(PanelBrush, null, bounds);

        MatrixModel? matrix = Matrix;
        if (matrix is null || matrix.Rows == 0 || matrix.Columns == 0)
        {
            return;
        }

        int rows = matrix.Rows;
        int columns = matrix.Columns;
        double gridWidth = columns * CellSize;
        double gridHeight = rows * CellSize;
        (double left, double top) = GetGridOrigin(matrix);
        double headerLeft = left - RowHeaderWidth;
        double headerTop = top - ColumnHeaderHeight;

        ulong covered = CoveredMask(matrix);
        ulong selected = SelectedRowsMask;

        // Column washes: covered by the current selection, or empty (impossible to cover).
        for (int column = 0; column < columns; column++)
        {
            double x = left + (column * CellSize);
            if (((covered >> column) & 1UL) != 0)
            {
                dc.DrawRectangle(CoveredWashBrush, null, new Rect(x, headerTop, CellSize, ColumnHeaderHeight + gridHeight));
            }
            else if (IsEmptyColumn(matrix, column))
            {
                dc.DrawRectangle(DangerWashBrush, null, new Rect(x, headerTop, CellSize, ColumnHeaderHeight + gridHeight));
            }
        }

        // Demonstration: newly covered columns flash mint, the active column gets a cyan wash.
        ulong flash = FlashColumnsMask;
        for (int column = 0; column < columns; column++)
        {
            if (((flash >> column) & 1UL) == 0)
            {
                continue;
            }

            double x = left + (column * CellSize);
            dc.DrawRectangle(FlashWashBrush, null, new Rect(x, headerTop, CellSize, ColumnHeaderHeight + gridHeight));
        }

        int activeColumn = ActiveColumn;
        if (activeColumn >= 0 && activeColumn < columns)
        {
            double x = left + (activeColumn * CellSize);
            dc.DrawRectangle(ActiveWashBrush, null, new Rect(x, headerTop, CellSize, ColumnHeaderHeight + gridHeight));
        }

        if (SchematicMode)
        {
            DrawMaskStrips(dc, rows, columns, covered, CandidateRowsMask, headerLeft, headerTop, left, top);
        }

        // Selected rows wash across the headers and the grid.
        for (int row = 0; row < rows; row++)
        {
            if (((selected >> row) & 1UL) == 0)
            {
                continue;
            }

            double y = top + (row * CellSize);
            dc.DrawRectangle(SelectedWashBrush, null, new Rect(headerLeft, y, RowHeaderWidth + gridWidth, CellSize));
        }

        // Grid lines.
        var gridPen = new Pen(GridBrush, 1);
        for (int column = 0; column <= columns; column++)
        {
            double x = left + (column * CellSize);
            dc.DrawLine(gridPen, new Point(x + 0.5, top), new Point(x + 0.5, top + gridHeight));
        }

        for (int row = 0; row <= rows; row++)
        {
            double y = top + (row * CellSize);
            dc.DrawLine(gridPen, new Point(left, y + 0.5), new Point(left + gridWidth, y + 0.5));
        }

        // Bits and schematic elements.
        if (SchematicMode)
        {
            DrawSchematicElements(dc, matrix, covered, selected, CandidateRowsMask, left, top);
        }
        else
        {
            double bitOnSize = Math.Clamp(CellSize * 0.42, 10, 24);
            double dotRadius = Math.Clamp(CellSize * 0.09, 2.4, 5);
            double corner = Math.Max(2, CellSize * 0.09);
            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    double cx = left + (column * CellSize) + (CellSize / 2);
                    double cy = top + (row * CellSize) + (CellSize / 2);

                    if (matrix[row, column])
                    {
                        dc.DrawRoundedRectangle(
                            BitOnBrush,
                            null,
                            new Rect(cx - (bitOnSize / 2), cy - (bitOnSize / 2), bitOnSize, bitOnSize),
                            corner,
                            corner);
                    }
                    else
                    {
                        dc.DrawEllipse(BitOffBrush, null, new Point(cx, cy), dotRadius, dotRadius);
                    }
                }
            }
        }

        double headerFontSize = Math.Clamp(CellSize * 0.38, 10, 15);

        // Header labels and markers.
        for (int column = 0; column < columns; column++)
        {
            double cx = left + (column * CellSize) + (CellSize / 2);
            double cy = headerTop + (ColumnHeaderHeight / 2);
            bool isCovered = ((covered >> column) & 1UL) != 0;
            bool isEmpty = IsEmptyColumn(matrix, column);
            Brush brush = column == activeColumn
                ? Brushes.White
                : isEmpty
                    ? DangerBrush
                    : isCovered
                        ? CoveredBrush
                        : HeaderBrush;
            DrawText(dc, (column + 1).ToString(CultureInfo.InvariantCulture), cx, cy, brush, headerFontSize, isCovered ? MonoBoldFace : MonoFace);

            double markerY = Padding + ColumnHeaderHeight - 2;
            if (isCovered)
            {
                dc.DrawRectangle(CoveredBrush, null, new Rect(cx - 8, markerY, 16, 2));
            }
            else if (isEmpty)
            {
                dc.DrawRectangle(DangerBrush, null, new Rect(cx - 8, markerY, 16, 2));
            }
        }

        for (int row = 0; row < rows; row++)
        {
            double cx = headerLeft + (RowHeaderWidth / 2);
            double cy = top + (row * CellSize) + (CellSize / 2);
            bool isSelected = ((selected >> row) & 1UL) != 0;
            bool isCandidate = ((CandidateRowsMask >> row) & 1UL) != 0;
            DrawText(
                dc,
                (row + 1).ToString(CultureInfo.InvariantCulture),
                cx,
                cy,
                isSelected ? SelectedBarBrush : isCandidate ? CoveredBrush : HeaderBrush,
                headerFontSize,
                isSelected ? MonoBoldFace : MonoFace);

            if (isSelected)
            {
                dc.DrawRectangle(SelectedBarBrush, null, new Rect(headerLeft + 2, cy - 9, 3, 18));
            }
        }

        // Active column outline during the demonstration.
        if (activeColumn >= 0 && activeColumn < columns)
        {
            double x = left + (activeColumn * CellSize);
            var pen = new Pen(SelectedBarBrush, 2);
            dc.DrawRectangle(null, pen, new Rect(x + 1, headerTop + 1, CellSize - 2, ColumnHeaderHeight + gridHeight - 2));
        }

        // Hover outline.
        if (_hoverRow >= 0 && _hoverColumn >= 0 && _hoverRow < rows && _hoverColumn < columns)
        {
            double x = left + (_hoverColumn * CellSize);
            double y = top + (_hoverRow * CellSize);
            var pen = new Pen(HoverBrush, 1.5);
            dc.DrawRectangle(null, pen, new Rect(x + 1, y + 1, CellSize - 2, CellSize - 2));
        }

        // Keyboard focus: only drawn while the grid owns focus.
        if (IsKeyboardFocused && _focusRow < rows && _focusColumn < columns)
        {
            double x = left + (_focusColumn * CellSize);
            double y = top + (_focusRow * CellSize);
            var pen = new Pen(SelectedBarBrush, 2);
            dc.DrawRectangle(null, pen, new Rect(x + 2, y + 2, CellSize - 4, CellSize - 4));
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        MatrixModel? matrix = Matrix;
        if (matrix is null)
        {
            return;
        }

        int row = _focusRow;
        int column = _focusColumn;
        switch (e.Key)
        {
            case Key.Left:
                column--;
                break;
            case Key.Right:
                column++;
                break;
            case Key.Up:
                row--;
                break;
            case Key.Down:
                row++;
                break;
            case Key.Space:
            case Key.Enter:
                CellToggled?.Invoke(this, new CellToggleEventArgs(_focusRow, _focusColumn));
                e.Handled = true;
                return;
            default:
                return;
        }

        _focusRow = Math.Clamp(row, 0, matrix.Rows - 1);
        _focusColumn = Math.Clamp(column, 0, matrix.Columns - 1);
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        InvalidateVisual();
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        InvalidateVisual();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!TryHit(e.GetPosition(this), out int row, out int column))
        {
            row = -1;
            column = -1;
        }

        if (row == _hoverRow && column == _hoverColumn)
        {
            return;
        }

        _hoverRow = row;
        _hoverColumn = column;
        Cursor = row >= 0 ? Cursors.Hand : Cursors.Arrow;
        InvalidateVisual();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoverRow < 0 && _hoverColumn < 0)
        {
            return;
        }

        _hoverRow = -1;
        _hoverColumn = -1;
        Cursor = Cursors.Arrow;
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (!TryHit(e.GetPosition(this), out int row, out int column))
        {
            return;
        }

        CellToggled?.Invoke(this, new CellToggleEventArgs(row, column));
        _focusRow = row;
        _focusColumn = column;
        Focus();
        InvalidateVisual();
        e.Handled = true;
    }

    private static object CoerceCellSize(DependencyObject d, object baseValue) =>
        Math.Clamp((double)baseValue, 18.0, 120.0);

    private static void OnMatrixChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var grid = (MatrixGrid)d;
        if (e.OldValue is MatrixModel oldMatrix)
        {
            oldMatrix.Changed -= grid.OnMatrixContentChanged;
        }

        if (e.NewValue is MatrixModel newMatrix)
        {
            newMatrix.Changed += grid.OnMatrixContentChanged;
        }

        grid.InvalidateMeasure();
        grid.InvalidateVisual();
    }

    private void OnMatrixContentChanged(object? sender, EventArgs e)
    {
        InvalidateMeasure();
        InvalidateVisual();
    }

    private bool TryHit(Point point, out int row, out int column)
    {
        row = -1;
        column = -1;

        MatrixModel? matrix = Matrix;
        if (matrix is null)
        {
            return false;
        }

        (double originX, double originY) = GetGridOrigin(matrix);
        double x = point.X - originX;
        double y = point.Y - originY;
        if (x < 0 || y < 0)
        {
            return false;
        }

        int candidateColumn = (int)(x / CellSize);
        int candidateRow = (int)(y / CellSize);
        if (candidateRow >= matrix.Rows || candidateColumn >= matrix.Columns)
        {
            return false;
        }

        row = candidateRow;
        column = candidateColumn;
        return true;
    }

    private (double Left, double Top) GetGridOrigin(MatrixModel matrix)
    {
        double contentWidth = (Padding * 2) + MyStripWidth + RowHeaderWidth + (matrix.Columns * CellSize);
        double contentHeight = (Padding * 2) + MxStripHeight + ColumnHeaderHeight + (matrix.Rows * CellSize);
        double offsetX = Math.Max(0, (RenderSize.Width - contentWidth) / 2);
        double offsetY = Math.Max(0, (RenderSize.Height - contentHeight) / 2);
        return (
            offsetX + Padding + MyStripWidth + RowHeaderWidth,
            offsetY + Padding + MxStripHeight + ColumnHeaderHeight);
    }

    private ulong CoveredMask(MatrixModel matrix)
    {
        ulong selected = SelectedRowsMask;
        ulong covered = 0;
        for (int row = 0; row < matrix.Rows; row++)
        {
            if (((selected >> row) & 1UL) == 0)
            {
                continue;
            }

            for (int column = 0; column < matrix.Columns; column++)
            {
                if (matrix[row, column])
                {
                    covered |= 1UL << column;
                }
            }
        }

        return covered;
    }

    private static bool IsEmptyColumn(MatrixModel matrix, int column)
    {
        for (int row = 0; row < matrix.Rows; row++)
        {
            if (matrix[row, column])
            {
                return false;
            }
        }

        return true;
    }

    private void DrawMaskStrips(
        DrawingContext dc,
        int rows,
        int columns,
        ulong covered,
        ulong candidates,
        double headerLeft,
        double headerTop,
        double left,
        double top)
    {
        double stripTop = headerTop - MxStripHeight;
        double stripLeft = headerLeft - MyStripWidth;

        dc.DrawRectangle(
            MaskStripBrush,
            null,
            new Rect(stripLeft, stripTop, MyStripWidth + RowHeaderWidth + (columns * CellSize), MxStripHeight));
        dc.DrawRectangle(
            MaskStripBrush,
            null,
            new Rect(stripLeft, headerTop, MyStripWidth, ColumnHeaderHeight + (rows * CellSize)));

        DrawText(dc, "MX", stripLeft + (MyStripWidth / 2), stripTop + (MxStripHeight / 2), MaskLabelBrush, 9, MonoBoldFace);
        DrawText(dc, "MY", stripLeft + (MyStripWidth / 2), headerTop + 10, MaskLabelBrush, 9, MonoBoldFace);

        double myCenterX = stripLeft + (MyStripWidth / 2);

        for (int column = 0; column < columns; column++)
        {
            bool on = ((covered >> column) & 1UL) == 0;
            DrawText(
                dc,
                on ? "1" : "0",
                left + (column * CellSize) + (CellSize / 2),
                stripTop + (MxStripHeight / 2),
                on ? MaskOnBrush : MaskOffBrush,
                9,
                MonoFace);
        }

        for (int row = 0; row < rows; row++)
        {
            bool on = ((candidates >> row) & 1UL) != 0;
            DrawText(
                dc,
                on ? "1" : "0",
                myCenterX,
                top + (row * CellSize) + (CellSize / 2),
                on ? CoveredBrush : MaskOffBrush,
                9,
                MonoFace);
        }
    }

    private void DrawSchematicElements(
        DrawingContext dc,
        MatrixModel matrix,
        ulong covered,
        ulong selected,
        ulong candidates,
        double left,
        double top)
    {
        double inset = Math.Max(2.5, CellSize * 0.09);
        double size = CellSize - (inset * 2);
        double bitFont = Math.Clamp(CellSize * 0.34, 9, 20);
        double stateFont = Math.Clamp(CellSize * 0.19, 6, 11);

        for (int row = 0; row < matrix.Rows; row++)
        {
            for (int column = 0; column < matrix.Columns; column++)
            {
                double x = left + (column * CellSize) + inset;
                double y = top + (row * CellSize) + inset;
                bool bit = matrix[row, column];
                bool coveredColumn = ((covered >> column) & 1UL) != 0;
                bool isSelected = ((selected >> row) & 1UL) != 0;
                bool isCandidate = ((candidates >> row) & 1UL) != 0;

                Brush fill = coveredColumn ? ElementMaskedBrush : ElementFillBrush;
                if (isSelected && !coveredColumn)
                {
                    fill = SelectedWashBrush;
                }

                Brush border = ElementBorderBrush;
                double thickness = 1;

                dc.DrawRoundedRectangle(fill, new Pen(border, thickness), new Rect(x, y, size, size), 3, 3);

                Brush textBrush = coveredColumn ? ElementDimText : bit ? BitOnBrush : BitOffText;
                DrawText(dc, bit ? "1" : "0", x + (size / 2), y + (size / 2) - 1, textBrush, bitFont, MonoBoldFace);

                if (coveredColumn)
                {
                    dc.DrawLine(
                        new Pen(ElementDimText, 1),
                        new Point(x + 4, y + 4),
                        new Point(x + size - 4, y + size - 4));
                }
                else
                {
                    DrawText(dc, bit ? "B" : "A", x + size - 7, y + size - 6, StateBrush, stateFont, MonoFace);
                }
            }
        }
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

    private static Brush Frozen(string hex)
    {
        var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
        brush.Freeze();
        return brush;
    }
}
