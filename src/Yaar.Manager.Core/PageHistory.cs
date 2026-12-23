namespace Yaar.Manager.Core;

/// <summary>A page the window shows or showed: the page object, the entry of the side bar it is marked under, what it is
/// (two steps of the same <paramref name="Place"/> are one) and the name Back gives it.</summary>
public sealed record PageStep(object Page, string Key, string Place, string Label);

/// <summary>The pages shown before, for the one Back of the window (change add-back-navigation, D1 and D3). It holds the page
/// objects, so a page comes back with its filter, tab and typed text.</summary>
public sealed class PageHistory
{
    /// <summary>More steps than anyone goes back; the oldest is dropped, so old pages do not stay in memory.</summary>
    public const int Most = 20;

    private readonly List<PageStep> _steps = [];

    public void Add(PageStep step)
    {
        _steps.Add(step);
        if (_steps.Count > Most)
        {
            _steps.RemoveAt(0);
        }
    }

    /// <summary>The page Back leads to: the newest one that <paramref name="available"/> still allows; null when there is none.</summary>
    public PageStep? Last(Func<PageStep, bool> available) => _steps.FindLast(s => available(s));

    /// <summary>Goes back to <see cref="Last"/> and drops it with the steps after it; there is no Forward.</summary>
    public PageStep? Take(Func<PageStep, bool> available)
    {
        var index = _steps.FindLastIndex(s => available(s));
        if (index < 0)
        {
            return null;
        }

        var step = _steps[index];
        _steps.RemoveRange(index, _steps.Count - index);
        return step;
    }

    public void Clear() => _steps.Clear();
}
