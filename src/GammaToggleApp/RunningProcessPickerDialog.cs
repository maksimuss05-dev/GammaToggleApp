using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace GammaToggleApp;

public sealed class RunningProcessPickerDialog : Window
{
    private readonly System.Windows.Controls.TextBox _searchBox;
    private readonly System.Windows.Controls.ListBox _listBox;
    private readonly List<string> _allProcesses;
    public string? SelectedProcess { get; private set; }

    public RunningProcessPickerDialog(List<string> processes)
    {
        _allProcesses = processes;

        Title = "Выбор процесса";
        Width = 420;
        Height = 480;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = System.Windows.Media.Brushes.Transparent;

        var border = new System.Windows.Controls.Border
        {
            Background = (System.Windows.Media.Brush)System.Windows.Application.Current.Resources["BgPanelBrush"],
            BorderBrush = (System.Windows.Media.Brush)System.Windows.Application.Current.Resources["BorderSubtleBrush"],
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(16)
        };

        var stack = new StackPanel();

        var titleBlock = new TextBlock
        {
            Text = "Запущенные приложения (.exe)",
            FontSize = 16,
            FontWeight = FontWeights.SemiBold,
            Foreground = (System.Windows.Media.Brush)System.Windows.Application.Current.Resources["TextPrimaryBrush"],
            Margin = new Thickness(0, 0, 0, 12)
        };
        stack.Children.Add(titleBlock);

        _searchBox = new System.Windows.Controls.TextBox
        {
            Style = (Style)System.Windows.Application.Current.Resources["NeonTextBox"],
            Margin = new Thickness(0, 0, 0, 10)
        };
        _searchBox.TextChanged += (_, _) => FilterList(_searchBox.Text);
        stack.Children.Add(_searchBox);

        _listBox = new System.Windows.Controls.ListBox
        {
            Background = System.Windows.Media.Brushes.Transparent,
            BorderBrush = (System.Windows.Media.Brush)System.Windows.Application.Current.Resources["BorderSubtleBrush"],
            BorderThickness = new Thickness(1),
            Height = 310,
            Foreground = (System.Windows.Media.Brush)System.Windows.Application.Current.Resources["TextPrimaryBrush"]
        };
        _listBox.MouseDoubleClick += (_, _) => {
            if (_listBox.SelectedItem is string item)
            {
                SelectedProcess = item;
                DialogResult = true;
                Close();
            }
        };
        stack.Children.Add(_listBox);

        var btnPanel = new StackPanel
        {
            Orientation = System.Windows.Controls.Orientation.Horizontal,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
            Margin = new Thickness(0, 12, 0, 0)
        };

        var okBtn = new System.Windows.Controls.Button
        {
            Style = (Style)System.Windows.Application.Current.Resources["NeonButton"],
            Content = "Выбрать",
            Width = 100,
            Margin = new Thickness(0, 0, 8, 0)
        };
        okBtn.Click += (_, _) => {
            if (_listBox.SelectedItem is string item)
            {
                SelectedProcess = item;
                DialogResult = true;
                Close();
            }
        };

        var cancelBtn = new System.Windows.Controls.Button
        {
            Style = (Style)System.Windows.Application.Current.Resources["NeonSecondaryButton"],
            Content = "Отмена",
            Width = 100
        };
        cancelBtn.Click += (_, _) => {
            DialogResult = false;
            Close();
        };

        btnPanel.Children.Add(okBtn);
        btnPanel.Children.Add(cancelBtn);
        stack.Children.Add(btnPanel);

        border.Child = stack;
        Content = border;

        PopulateList(_allProcesses);
    }

    private void PopulateList(IEnumerable<string> items)
    {
        _listBox.Items.Clear();
        foreach (var item in items)
        {
            _listBox.Items.Add(item);
        }
        if (_listBox.Items.Count > 0)
        {
            _listBox.SelectedIndex = 0;
        }
    }

    private void FilterList(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            PopulateList(_allProcesses);
            return;
        }

        var filtered = _allProcesses.Where(p => p.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        PopulateList(filtered);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        DragMove();
    }
}
