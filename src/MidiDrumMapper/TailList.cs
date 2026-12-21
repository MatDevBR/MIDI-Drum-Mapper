using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace MidiDrumMapper;

/// <summary>
/// A capped, virtualized ListBox that follows new rows only while the user is at the bottom.
/// Scrolled up, the rows being read stay put: each eviction of the oldest row moves the offset up one item.
/// Used by the MIDI Monitor (500 rows) and the Diagnostics log (300 rows).
/// </summary>
sealed class TailList
{
    public readonly ListBox List;
    private readonly int _max;
    private ScrollViewer? _sv;
    private bool _follow = true;
    private double? _target; // offset requested in this burst, before layout catches up

    public TailList(int max)
    {
        _max = max;
        List = new ListBox { FontSize = 12, Background = Theme.Surface1, BorderBrush = Theme.Divider, BorderThickness = new Thickness(1), Padding = new Thickness(0, 2, 0, 2) };
        ScrollViewer.SetHorizontalScrollBarVisibility(List, ScrollBarVisibility.Disabled);
        ScrollViewer.SetCanContentScroll(List, true); // offsets count items
        VirtualizingPanel.SetIsVirtualizing(List, true);
        VirtualizingPanel.SetVirtualizationMode(List, VirtualizationMode.Recycling);
        VirtualizingPanel.SetScrollUnit(List, ScrollUnit.Item);
        // A hidden page gets no layout: catch up with the end when it is shown again.
        List.IsVisibleChanged += (_, e) =>
        {
            if (e.NewValue is true && _follow) List.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => Viewer()?.ScrollToEnd());
        };
    }

    public int Count => List.Items.Count;

    public void Add(object row)
    {
        var sv = Viewer();
        List.Items.Add(row);
        if (List.Items.Count > _max)
        {
            List.Items.RemoveAt(0);
            if (!_follow && sv is not null)
            {
                _target = Math.Max(0, (_target ?? sv.VerticalOffset) - 1);
                sv.ScrollToVerticalOffset(_target.Value);
            }
        }
        if (_follow) sv?.ScrollToEnd();
    }

    public void Clear()
    {
        List.Items.Clear();
        _follow = true;
        _target = null;
    }

    private ScrollViewer? Viewer()
    {
        if (_sv is not null) return _sv;
        List.ApplyTemplate();
        _sv = Find(List);
        if (_sv is not null)
            _sv.ScrollChanged += (_, e) =>
            {
                _target = null;
                if (e.ViewportHeightChange != 0 && _follow) { _sv.ScrollToEnd(); return; } // resized while following: stay on the newest
                // Only a scroll by the user (or by the eviction above) decides whether to follow, not new rows or a resize.
                if (e.ExtentHeightChange == 0 && e.ViewportHeightChange == 0)
                    _follow = _sv.VerticalOffset >= _sv.ScrollableHeight - 1;
            };
        return _sv;
    }

    private static ScrollViewer? Find(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is ScrollViewer sv) return sv;
            if (Find(child) is { } found) return found;
        }
        return null;
    }
}
