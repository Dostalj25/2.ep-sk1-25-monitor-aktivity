using System.Collections.ObjectModel;
using ActivityMonitor.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ActivityMonitor.ViewModels;

/// <summary>Base class of every page; receives each new snapshot on the UI thread.</summary>
public abstract class PageViewModel : ObservableObject
{
    public virtual void Update(SystemSnapshot snapshot) { }

    /// <summary>Updates a list in place (only changed items are replaced) so the UI does not flicker.</summary>
    protected static void Sync<T>(ObservableCollection<T> target, IReadOnlyList<T> source)
    {
        for (int i = 0; i < source.Count; i++)
        {
            if (i >= target.Count) target.Add(source[i]);
            else if (!EqualityComparer<T>.Default.Equals(target[i], source[i])) target[i] = source[i];
        }
        while (target.Count > source.Count) target.RemoveAt(target.Count - 1);
    }
}
