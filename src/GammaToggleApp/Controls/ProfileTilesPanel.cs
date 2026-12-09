using System.Windows;

namespace GammaToggleApp.Controls;

/// <summary>Сетка профилей: ровно 2 колонки, компактные плитки по центру ячейки.</summary>
public sealed class ProfileTilesPanel : System.Windows.Controls.Panel
{
    public const double TileWidth = 276;
    public const double TileHeight = 70;
    public const double TileCornerRadius = 35;
    public static readonly CornerRadius TileCorner = new(TileCornerRadius);
    public const double CellGap = 12;

    public static readonly DependencyProperty ColumnsProperty =
        DependencyProperty.Register(
            nameof(Columns),
            typeof(int),
            typeof(ProfileTilesPanel),
            new FrameworkPropertyMetadata(2, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public int Columns
    {
        get => (int)GetValue(ColumnsProperty);
        set => SetValue(ColumnsProperty, value);
    }

    protected override System.Windows.Size MeasureOverride(System.Windows.Size constraint)
    {
        if (InternalChildren.Count == 0)
        {
            return new System.Windows.Size(0, 0);
        }

        var columns = Math.Max(1, Columns);
        var rows = (int)Math.Ceiling(InternalChildren.Count / (double)columns);
        var availableWidth = double.IsPositiveInfinity(constraint.Width) ? 520 : constraint.Width;
        
        double cellWidth;
        if (columns == 1)
        {
            // В режиме 1 колонки растягиваем плитку на всю доступную ширину
            cellWidth = availableWidth;
        }
        else
        {
            cellWidth = Math.Max(TileWidth, (availableWidth - CellGap * (columns - 1)) / columns);
        }

        foreach (UIElement child in InternalChildren)
        {
            child.Measure(new System.Windows.Size(cellWidth, TileHeight));
        }

        var height = rows * TileHeight + Math.Max(0, rows - 1) * CellGap;
        var width = double.IsPositiveInfinity(constraint.Width)
            ? columns * TileWidth + (columns - 1) * CellGap
            : availableWidth;

        return new System.Windows.Size(width, height);
    }

    protected override System.Windows.Size ArrangeOverride(System.Windows.Size finalSize)
    {
        var columns = Math.Max(1, Columns);
        var cellWidth = (finalSize.Width - CellGap * (columns - 1)) / columns;

        for (var i = 0; i < InternalChildren.Count; i++)
        {
            var col = i % columns;
            var row = i / columns;
            var x = col * (cellWidth + CellGap);
            
            double childWidth;
            if (columns == 1)
            {
                // В режиме 1 колонки растягиваем на всю ширину ячейки
                childWidth = cellWidth;
            }
            else
            {
                childWidth = TileWidth;
                x += Math.Max(0, (cellWidth - TileWidth) / 2);
            }
            
            var y = row * (TileHeight + CellGap);
            InternalChildren[i].Arrange(new Rect(x, y, childWidth, TileHeight));
        }

        return finalSize;
    }
}
