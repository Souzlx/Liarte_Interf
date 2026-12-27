using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using LIARTE.Modules.Assistant.Domain;

namespace LIARTE.Modules.Assistant.UI.Views;

/// <summary>Tabela de uma resposta com duas listas. As colunas dependem da pergunta, por isso é montada aqui.</summary>
public sealed class AnswerTableGrid : Grid
{
    public static readonly StyledProperty<AnswerTable?> TableProperty = AvaloniaProperty.Register<AnswerTableGrid, AnswerTable?>(nameof(Table));

    static AnswerTableGrid()
    {
        TableProperty.Changed.AddClassHandler<AnswerTableGrid>((grid, _) => grid.Fill());
    }

    public AnswerTable? Table
    {
        get => GetValue(TableProperty);
        set => SetValue(TableProperty, value);
    }

    private void Fill()
    {
        Children.Clear();
        ColumnDefinitions.Clear();
        RowDefinitions.Clear();
        if (Table is not { } table)
        {
            return;
        }

        ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        foreach (var _ in table.Columns)
        {
            ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
        }

        RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        Place(Text(table.Corner, "small muted", 220), 0, 0);
        for (var column = 0; column < table.Columns.Count; column++)
        {
            Place(Text(table.Columns[column], "small muted", 100, IsNumber(table, column)), 0, column + 1);
        }

        foreach (var row in table.Rows)
        {
            var index = RowDefinitions.Count;
            RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var line = new Border { BorderThickness = new Thickness(0, 1, 0, 0), IsHitTestVisible = false };
            line[!Border.BorderBrushProperty] = this.GetResourceObservable("StrokeBrush").ToBinding();
            SetRow(line, index);
            SetColumnSpan(line, ColumnDefinitions.Count);
            Children.Add(line);
            Place(Text(row.Label, row.IsTotal ? "strong" : "", 220), index, 0);
            for (var column = 0; column < row.Cells.Count; column++)
            {
                Place(Cell(row.Cells[column], IsNumber(table, column), row.IsTotal || (table.ClosesRows && column == row.Cells.Count - 1), $"{row.Label}, {table.Columns[column]}"), index, column + 1);
            }
        }
    }

    /// <summary>Com um nome por linha, só a primeira coluna é texto; com vários, todas são.</summary>
    private static bool IsNumber(AnswerTable table, int column) => !table.HasNames || (table.IsSingle && column > 0);

    private static Control Cell(AnswerCell cell, bool isNumber, bool isStrong, string name)
    {
        var text = Text(cell.Text, isStrong ? "strong" : "", isNumber ? 140 : 180, isNumber);
        if (cell.Text.Length > 0)
        {
            AutomationProperties.SetName(text, $"{name}: {(cell.Exact.Length > 0 ? cell.Exact : cell.Text)}");
        }

        if (cell.Exact.Length > 0 && cell.Exact != cell.Text)
        {
            text.Background = Brushes.Transparent;
            ToolTip.SetTip(text, cell.Exact);
        }

        return cell.Detail.Length == 0 ? text
            : new StackPanel { Spacing = 2, Children = { text, Text(cell.Detail, "small muted", 180) } };
    }

    private static TextBlock Text(string text, string classes, double width, bool isNumber = false)
    {
        var block = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, MaxWidth = width };
        block.Classes.AddRange(classes.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (isNumber)
        {
            block.Classes.Add("number");
        }

        block.HorizontalAlignment = isNumber ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        return block;
    }

    private void Place(Control control, int row, int column)
    {
        control.Margin = new Thickness(column == 0 ? 0 : 12, row == 0 ? 0 : 8, 0, row == 0 ? 6 : 8);
        control.VerticalAlignment = row == 0 ? VerticalAlignment.Bottom : VerticalAlignment.Top;
        SetRow(control, row);
        SetColumn(control, column);
        Children.Add(control);
    }
}
