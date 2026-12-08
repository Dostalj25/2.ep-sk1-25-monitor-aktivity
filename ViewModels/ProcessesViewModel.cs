using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using ActivityMonitor.Models;
using ActivityMonitor.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ActivityMonitor.ViewModels;

public sealed partial class ProcessesViewModel : PageViewModel
{
    private readonly Dictionary<int, ProcessItemViewModel> _all = new();

    /// <summary>Visible, filtered and sorted rows. Updated row by row (insert/remove), never rebuilt.</summary>
    public ObservableCollection<ProcessItemViewModel> Items { get; } = new();

    [ObservableProperty] private string _searchText = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(KillCommand), nameof(ShowDetailCommand))]
    private ProcessItemViewModel? _selectedProcess;

    [ObservableProperty] private string _summary = "";

    public string SortColumn { get; private set; } = nameof(ProcessItemViewModel.Cpu);
    public ListSortDirection SortDirection { get; private set; } = ListSortDirection.Descending;

    partial void OnSearchTextChanged(string value) => ApplyView();

    /// <summary>Clicking the same header toggles the direction; numbers start descending.</summary>
    public void SortBy(string column)
    {
        if (column == SortColumn)
            SortDirection = SortDirection == ListSortDirection.Ascending ? ListSortDirection.Descending : ListSortDirection.Ascending;
        else
        {
            SortColumn = column;
            SortDirection = column is nameof(ProcessItemViewModel.Name) or nameof(ProcessItemViewModel.User) or nameof(ProcessItemViewModel.Pid)
                ? ListSortDirection.Ascending
                : ListSortDirection.Descending;
        }
        ApplyView();
    }

    public override void Update(SystemSnapshot s)
    {
        var seen = new HashSet<int>();
        foreach (var sample in s.Processes)
        {
            seen.Add(sample.Pid);
            if (_all.TryGetValue(sample.Pid, out var item)) item.Update(sample);
            else _all[sample.Pid] = new ProcessItemViewModel(sample);
        }
        foreach (var pid in _all.Keys.Where(pid => !seen.Contains(pid)).ToList())
            _all.Remove(pid);

        Summary = $"{s.Processes.Count} procesů · {s.ThreadCount} vláken";
        ApplyView();
    }

    private void ApplyView()
    {
        var selected = SelectedProcess;
        string filter = SearchText.Trim();
        var desired = _all.Values
            .Where(p => filter.Length == 0 || p.Name.Contains(filter, StringComparison.CurrentCultureIgnoreCase))
            .ToList();

        Comparison<ProcessItemViewModel> compare = SortColumn switch
        {
            nameof(ProcessItemViewModel.Name) => (a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase),
            nameof(ProcessItemViewModel.Memory) => (a, b) => a.Memory.CompareTo(b.Memory),
            nameof(ProcessItemViewModel.Threads) => (a, b) => a.Threads.CompareTo(b.Threads),
            nameof(ProcessItemViewModel.Pid) => (a, b) => a.Pid.CompareTo(b.Pid),
            nameof(ProcessItemViewModel.User) => (a, b) => string.Compare(a.User, b.User, StringComparison.CurrentCultureIgnoreCase),
            _ => (a, b) => a.Cpu.CompareTo(b.Cpu),
        };
        int sign = SortDirection == ListSortDirection.Ascending ? 1 : -1;
        desired.Sort((a, b) =>
        {
            int r = compare(a, b) * sign;
            return r != 0 ? r : a.Pid.CompareTo(b.Pid);
        });

        // Remove rows that are gone, then move/insert so Items matches the desired order.
        var keep = desired.ToHashSet();
        for (int i = Items.Count - 1; i >= 0; i--)
            if (!keep.Contains(Items[i])) Items.RemoveAt(i);

        for (int i = 0; i < desired.Count; i++)
        {
            if (i < Items.Count && ReferenceEquals(Items[i], desired[i])) continue;
            // Remove + Insert instead of Move: Avalonia's DataGrid does not reorder rows on a Move notification.
            int from = Items.IndexOf(desired[i]); // ponytail: O(n) lookup per moved row; fine for ~1000 processes
            if (from >= 0) Items.RemoveAt(from);
            Items.Insert(i, desired[i]);
        }

        // A moved row can lose its selection in the grid; put it back.
        if (selected is not null && keep.Contains(selected) && !ReferenceEquals(SelectedProcess, selected))
            SelectedProcess = selected;
    }

    private bool HasSelection() => SelectedProcess is not null;

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private async Task KillAsync()
    {
        if (SelectedProcess is not { } target) return;

        bool confirmed = await DialogService.ConfirmAsync(
            "Ukončit proces?",
            $"Opravdu chcete ukončit proces „{target.Name}“ (PID {target.Pid})?\nNeuložená data v tomto procesu budou ztracena.",
            "Ukončit proces");
        if (!confirmed) return;

        try
        {
            using var process = Process.GetProcessById(target.Pid);
            process.Kill();
        }
        catch (ArgumentException)
        {
            // process already exited
        }
        catch (Exception ex)
        {
            await DialogService.ShowAsync("Proces nelze ukončit",
                $"„{target.Name}“ (PID {target.Pid}) se nepodařilo ukončit.\n{ex.Message}\n\n" +
                "Procesy jiných uživatelů a systému lze ukončit jen s oprávněním správce.");
        }
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private async Task ShowDetailAsync()
    {
        if (SelectedProcess is not { } target) return;
        var detail = await Task.Run(() => ProcessDetails.Read(target.Pid, target.Name, target.User, target.Path));
        if (detail is null)
            await DialogService.ShowAsync("Proces už neběží", $"Proces „{target.Name}“ (PID {target.Pid}) mezitím skončil.");
        else
            await DialogService.ShowAsync(target.Name, detail);
    }
}
