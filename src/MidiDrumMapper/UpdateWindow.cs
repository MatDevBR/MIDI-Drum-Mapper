using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Threading;
using MidiDrumMapper.Core;
using MidiDrumMapper.Core.Updates;
using static MidiDrumMapper.Theme;

namespace MidiDrumMapper;

/// <summary>
/// The update, step by step: opened only by its button in the tab bar or by the ⋯ menu. Nothing is downloaded or
/// installed without a click here, and never while the output is on or a session is being recorded. Closing it doesn't
/// stop a download.
/// </summary>
sealed class UpdateWindow : Window
{
    private readonly Updater _updater;
    private readonly Session _s;
    private readonly Func<bool> _saveFirst;
    private readonly TextBlock _title = T("", 16, bold: true), _new = Value(), _status = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    private readonly StackPanel _newColumn, _notesPart;
    private readonly TextBox _notes = new()
    {
        IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 200, Padding = new Thickness(4, 4, 1, 4), Margin = new Thickness(0, 6, 0, 0),
        VerticalContentAlignment = VerticalAlignment.Stretch, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
    };
    private readonly ProgressBar _bar = new() { Margin = new Thickness(0, 8, 0, 0) };
    private readonly Button _inline = Btn("", (_, _) => { }, 0), _main = Btn("", (_, _) => { }, 0), _close = Btn("", (_, _) => { }, 72);
    private readonly CheckBox _auto = new() { Content = Tr("Check automatically"), VerticalAlignment = VerticalAlignment.Center };
    private readonly StackPanel _root;
    private Action? _inlineAction, _mainAction;
    private bool _noBrowser;
    private (UpdateState, bool Output, bool Recording, bool Auto, bool NoBrowser)? _shown;
    private object? _shownStep;

    /// <summary>The tab bar's button: hidden until there is a version to show.</summary>
    public static void ShowEntry(Button b, UpdateState state)
    {
        b.Visibility = state.Release is null ? Visibility.Collapsed : Visibility.Visible;
        if (state.Release is not { } release) return;
        var (text, tip) = state switch
        {
            { Step: UpdateStep.Downloading } => (Tr("Downloading…"), Tf($"Downloading version {release.Version}")),
            { Error: not null } => (Tf($"Update {release.Version}"), Tr("The update didn't finish. Click to see why.")),
            { Step: UpdateStep.Ready } => (Tr("Update ready"), Tf($"Version {release.Version} is ready to install")),
            _ => (Tf($"Update {release.Version}"), Tr("See what's new. Nothing installs by itself.")),
        };
        if (tip.Equals(b.ToolTip)) return; // each 1% of a download is a new state with the same button
        EntryFace(b, "M6,1.5 V8 M3,5.2 L6,8.2 L9,5.2 M2,10.5 H10", text, tip);
        AutomationProperties.SetName(b, $"{text}. {tip}");
    }

    /// <summary>saveFirst: saves or drops unsaved edits before installing; false when cancelled.</summary>
    public UpdateWindow(Window owner, Updater updater, Session session, Func<bool> saveFirst)
    {
        (_updater, _s, _saveFirst) = (updater, session, saveFirst);
        Title = Tr("Updates");
        Owner = owner;
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        UseLayoutRounding = true;
        Resources = CreateResources();
        UseDarkTitleBar(this);
        Background = Bg;
        Foreground = Fg;
        FontFamily = Ui;
        FontSize = 13;

        var installed = Value();
        installed.Text = updater.Installed.ToString();
        _newColumn = new StackPanel { Children = { T(Tr("NEW VERSION"), 11, Muted, bold: true), _new } };
        var versions = new StackPanel
        {
            Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0),
            Children = { new StackPanel { MinWidth = 120, Margin = new Thickness(0, 0, 24, 0), Children = { T(Tr("INSTALLED"), 11, Muted, bold: true), installed } }, _newColumn },
        };
        _notesPart = new StackPanel { Margin = new Thickness(0, 16, 0, 0), Children = { T(Tr("WHAT'S NEW"), 11, Muted, bold: true), _notes } };
        AutomationProperties.SetName(_notes, Tr("What's new"));
        AutomationProperties.SetName(_bar, Tr("Download progress"));
        AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);

        _inline.Margin = new Thickness(12, 0, 0, 0);
        _inline.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(_inline, Dock.Right);
        var status = new DockPanel { MinHeight = 52, Margin = new Thickness(0, 10, 0, 0), Children = { _inline, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { _status, _bar } } } };

        // No default button and no button with the focus: with the output on, a pad sends real keys to this window.
        _inline.Click += (_, _) => { Home(); _inlineAction?.Invoke(); Refresh(); };
        _main.Click += (_, _) => { Home(); _mainAction?.Invoke(); Refresh(); };
        _main.Height = _close.Height = 32;
        _main.Margin = new Thickness(0, 0, 8, 0);
        _main.SetResourceReference(StyleProperty, "Primary");
        _close.IsCancel = true;
        _close.Click += (_, _) => Close();
        _auto.IsChecked = updater.AutoCheck;
        _auto.ToolTip = Tr("When the app starts and every few hours. No profile, setting or usage data is sent.");
        _auto.Click += (_, _) => { _updater.SetAutoCheck(_auto.IsChecked == true); Home(); Refresh(); };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right, Children = { _main, _close } };
        var footerRow = new DockPanel { Children = { _auto, buttons } };
        var footer = new Border { Background = Surface1, BorderBrush = Divider, BorderThickness = new Thickness(0, 1, 0, 0), Height = 56, Padding = new Thickness(20, 0, 16, 0), Child = footerRow };
        Content = _root = new StackPanel
        {
            Width = 520, Background = Bg, Focusable = true, FocusVisualStyle = null,
            Children = { new StackPanel { Margin = new Thickness(20, 18, 20, 10), Children = { _title, versions, _notesPart, status } }, footer },
        };

        var timer = new DispatcherTimer(TimeSpan.FromMilliseconds(100), DispatcherPriority.Normal, (_, _) => Refresh(), Dispatcher);
        Closed += (_, _) => timer.Stop();
        Loaded += (_, _) => Home();
        Refresh();
    }

    private static TextBlock Value() => new() { FontFamily = Mono, FontSize = 13, Margin = new Thickness(0, 4, 0, 0) };

    /// <summary>The focus rests on the notes, or on nothing that a key can press.</summary>
    private void Home() { if (_notesPart.Visibility == Visibility.Visible) _notes.Focus(); else _root.Focus(); }

    private static long Mb(long bytes) => (long)Math.Round(bytes / 1048576.0);

    private void Refresh()
    {
        var state = _updater.State;
        var now = (state, _s.OutputEnabled, _s.RecordingPath is not null, _updater.AutoCheck, _noBrowser);
        if (now == _shown) return;
        _shown = now;
        if (state.Step == UpdateStep.Closing) { Close(); return; } // and the main window after it

        var release = state.Release;
        _title.Text = release is null ? Tr("Updates") : Tf($"Version {release.Version} is available");
        _newColumn.Visibility = _notesPart.Visibility = release is null ? Visibility.Collapsed : Visibility.Visible;
        if (release is not null)
        {
            _new.Text = release.Package is null ? release.Version.ToString() : $"{release.Version}  ·  {Mb(release.Size)} MB";
            string notes = ReleaseFeed.Notes(release.Notes, Lang.Current);
            if (notes == "") notes = Tr("No notes for this version.");
            if (_notes.Text != notes) _notes.Text = notes;
        }

        // One status line, its button, the main button and the way out, for each step.
        string text = "", close = Tr("Close");
        string? inline = null, main = null;
        bool enabled = true;
        _inlineAction = _mainAction = null;
        var color = Fg2;
        _bar.Visibility = Visibility.Collapsed;
        switch (state.Step)
        {
            case UpdateStep.None or UpdateStep.Checking:
                (main, _mainAction, enabled) = (Tr("Check now"), _updater.Check, state.Step == UpdateStep.None);
                text = state.Step == UpdateStep.Checking ? Tr("Checking…")
                    : state.CheckedAt?.ToString("HH:mm") is { } time ? Tf($"You have the latest version. Checked at {time}.")
                    : _updater.AutoCheck ? Tr("Not checked yet.") : Tr("Automatic checks are off.");
                break;
            case UpdateStep.Available when release!.Package is null:
                text = Tr("This copy can't update itself. Get the new version from the download page.");
                (main, _mainAction) = (Tr("Open download page"), OpenPage);
                break;
            case UpdateStep.Available:
                (main, _mainAction, close) = (Tr("Update"), _updater.Download, Tr("Later"));
                break;
            case UpdateStep.Downloading when state.Done >= release!.Size:
                text = Tr("Checking the file…");
                break;
            case UpdateStep.Downloading:
                long percent = state.Done * 100 / release!.Size;
                text = Tf($"Downloading… {percent}% · {Mb(state.Done)} of {Mb(release.Size)} MB") + "\n" + Tr("You can close this window. The download continues.");
                (_bar.Value, _bar.Visibility) = (percent, Visibility.Visible);
                (inline, _inlineAction) = (Tr("Cancel download"), _updater.Cancel);
                break;
            case UpdateStep.Installing:
                text = Tr("Starting the update…");
                break;
            case UpdateStep.Ready:
                (main, _mainAction, close) = (Tr("Install and reopen"), Install, Tr("Later"));
                enabled = !_s.OutputEnabled && _s.RecordingPath is null;
                if (_s.OutputEnabled) (text, inline, _inlineAction) = (Tr("Output is on. Turn it off to install."), Tr("Turn output off"), () => { if (_s.OutputEnabled) _s.Toggle(); });
                else if (_s.RecordingPath is not null) (text, inline, _inlineAction) = (Tr("A session is being recorded. Stop it to install."), Tr("Stop recording"), _s.StopRecording);
                else text = Tr("Ready to install. The app closes, updates and opens again.") + (_updater.AllUsers ? "\n" + Tr("Windows will ask for permission and show the publisher as unknown.") : "");
                break;
        }
        if (state.Error is { } error && enabled)
        {
            (text, color, close) = (Message(error, release), Bad, Tr("Close"));
            if (state.Step != UpdateStep.None) main = Tr("Try again");
            if (error is UpdateError.NotInstalled or UpdateError.NoAccess) (inline, _inlineAction) = (Tr("Open download page"), OpenPage);
        }
        if (_noBrowser) (text, color) = (Tr("Couldn't open the browser. Go to github.com/MatDevBR/MIDI-Drum-Mapper/releases"), Bad);

        _status.Text = text;
        _status.Foreground = color;
        Set(_inline, inline, true);
        Set(_main, main, enabled);
        _close.Content = close;
        _close.IsEnabled = state.Step != UpdateStep.Installing;

        object step = (state.Step, state.Error, now.OutputEnabled, now.Item3, _noBrowser);
        if (step.Equals(_shownStep)) return; // the percentage only
        if (_shownStep is not null)
        {
            Home(); // the focused button may be gone or mean something else now
            UIElementAutomationPeer.CreatePeerForElement(_status)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }
        _shownStep = step;
#if UPDATE_TEST
        if (state.Error is not null) Dispatcher.BeginInvoke(Close);
        else if (_main.IsEnabled && state.Step is UpdateStep.Available or UpdateStep.Ready) Dispatcher.BeginInvoke(() => _main.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)));
#endif
    }

    private static void Set(Button b, string? text, bool enabled)
    {
        b.Visibility = text is null ? Visibility.Collapsed : Visibility.Visible;
        b.Content = text;
        b.IsEnabled = enabled;
    }

    private string Message(UpdateError error, Release? release) => error switch
    {
        UpdateError.Offline => Tr("No internet connection. The app works normally without it."),
        UpdateError.ServerBusy => Tr("GitHub isn't answering right now. Try again later."),
        UpdateError.Interrupted => release is null ? Tr("GitHub isn't answering right now. Try again later.") : Tr("The download was interrupted. Nothing was changed."),
        UpdateError.Damaged => Tr("The file is damaged or incomplete, so it was deleted. Download it again."),
        UpdateError.NotOfficial => Tr("This update couldn't be confirmed as official, so it wasn't installed. Nothing was changed."),
        UpdateError.NoAccess => Tr("The app can't save files in its folder. Move the folder to Desktop, for example, and try again."),
        UpdateError.NoRoom => Tf($"Not enough disk space. Free {Updater.RoomFor(release!) >> 20} MB and try again."),
        UpdateError.AnotherCopy => Tr("MIDI Drum Mapper is open in another window. Close it and try again."),
        _ => Tf($"The update wasn't installed. You still have version {_updater.Installed}."),
    };

    /// <summary>The click is the permission to install. The output may have come on since the last refresh (global hotkey).</summary>
    private void Install()
    {
        if (!_s.OutputEnabled && _s.RecordingPath is null && _saveFirst()) _updater.Install();
    }

    /// <summary>Not while the installer is starting: the main window must follow its answer.</summary>
    protected override void OnClosing(CancelEventArgs e)
    {
        e.Cancel = _updater.State.Step == UpdateStep.Installing;
        base.OnClosing(e);
    }

    private void OpenPage()
    {
        _noBrowser = false;
        try { Process.Start(new ProcessStartInfo(Updater.DownloadPage) { UseShellExecute = true })?.Dispose(); }
        catch (Win32Exception) { _noBrowser = true; }
    }
}
