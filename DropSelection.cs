using System;
using System.Collections.Generic;
using System.Linq;

namespace Orbit;

/// <summary>Click, Ctrl+click and Shift+click selection for the Dropzone's items.</summary>
public sealed class DropSelection(IList<FileItem> items)
{
    FileItem anchor;
    Action onRelease;

    public List<FileItem> Selected => items.Where(f => f.IsDzSelected).ToList();

    public void Press(FileItem f, bool ctrl, bool shift)
    {
        // Pressing a selected item may be the start of a drag, so the selection only changes once the button is released.
        if (f.IsDzSelected) { onRelease = () => Apply(f, ctrl, shift); return; }
        onRelease = null;
        Apply(f, ctrl, shift);
    }

    public void Release()
    {
        var apply = onRelease;
        onRelease = null;
        apply?.Invoke();
    }

    public void CancelRelease() => onRelease = null;

    public void Clear()
    {
        anchor = null;
        onRelease = null;
        foreach (var f in items) f.IsDzSelected = false;
    }

    void Apply(FileItem f, bool ctrl, bool shift)
    {
        int from = shift ? items.IndexOf(anchor) : -1;
        if (from >= 0)
        {
            int to = items.IndexOf(f);
            for (int i = 0; i < items.Count; i++)
                items[i].IsDzSelected = (i >= Math.Min(from, to) && i <= Math.Max(from, to)) || (ctrl && items[i].IsDzSelected);
            return;
        }
        anchor = f;
        if (ctrl) f.IsDzSelected = !f.IsDzSelected;
        else foreach (var x in items) x.IsDzSelected = ReferenceEquals(x, f);
    }
}
