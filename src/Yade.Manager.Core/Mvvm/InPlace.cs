using System.Collections.ObjectModel;

namespace Yade.Manager.Core.Mvvm;

/// <summary>Brings a list of the window up to date without emptying it. A drop-down whose entry leaves the list, even for a
/// moment, chooses nothing and tells the view model so; an unchanged list must therefore not be touched.</summary>
public static class InPlace
{
    public static void Update<T>(ObservableCollection<T> target, IReadOnlyList<T> wanted)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(wanted);
        for (var i = target.Count - 1; i >= 0; i--)
        {
            if (!wanted.Contains(target[i]))
            {
                target.RemoveAt(i);
            }
        }

        for (var i = 0; i < wanted.Count; i++)
        {
            if (i >= target.Count || !EqualityComparer<T>.Default.Equals(target[i], wanted[i]))
            {
                var at = target.IndexOf(wanted[i]);
                if (at > i)
                {
                    target.Move(at, i);
                }
                else
                {
                    target.Insert(i, wanted[i]);
                }
            }
        }

        while (target.Count > wanted.Count)
        {
            target.RemoveAt(target.Count - 1);
        }
    }
}
