using System.ComponentModel;
using ActivityMonitor.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace ActivityMonitor.Views;

public partial class ProcessesView : UserControl
{
    private readonly Dictionary<DataGridColumn, string> _headers = new();

    public ProcessesView()
    {
        InitializeComponent();
        foreach (var column in ProcessGrid.Columns)
            if (column.Header is string text) _headers[column] = text;
    }

    private ProcessesViewModel? ViewModel => DataContext as ProcessesViewModel;

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        UpdateHeaders();
        // Bring the selected row back into view when returning to this page.
        if (ViewModel?.SelectedProcess is { } selected) ProcessGrid.ScrollIntoView(selected, null);
    }

    // Sorting is done by the view model (live re-sorting that keeps rows, selection and scroll).
    private void OnSorting(object? sender, DataGridColumnEventArgs e)
    {
        e.Handled = true;
        if (ViewModel is null || string.IsNullOrEmpty(e.Column.SortMemberPath)) return;
        ViewModel.SortBy(e.Column.SortMemberPath);
        UpdateHeaders();
    }

    private void UpdateHeaders()
    {
        if (ViewModel is null) return;
        foreach (var (column, text) in _headers)
        {
            column.Header = column.SortMemberPath == ViewModel.SortColumn
                ? $"{text} {(ViewModel.SortDirection == ListSortDirection.Ascending ? "▲" : "▼")}"
                : text;
        }
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        // Only a double-click on a row (not on a header or empty space) opens the detail.
        if ((e.Source as Visual)?.FindAncestorOfType<DataGridRow>(includeSelf: true) is null) return;
        if (ViewModel?.ShowDetailCommand.CanExecute(null) == true) ViewModel.ShowDetailCommand.Execute(null);
    }
}
