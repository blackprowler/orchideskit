using System.Data.Common;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Orchideskit;

public partial class EventRemovalWindow : Window
{
    private readonly ActivityEntry[] _targets = [];
    public required OrchidStore Store { get; init; }

    public EventRemovalWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => Cancel.Focus(NavigationMethod.Tab);
        Cancel.Click += (_, _) => Close(false);
    }

    internal EventRemovalWindow(ActivityEntry[] targets, IEnumerable<Orchid> plants) : this()
    {
        _targets = targets;
        Targets.ItemsSource = targets.Select(entry => new ActivityEntryRow(entry)).ToArray();
        if (targets.Length > 1)
            Height = 520;
        var restoring = targets[0].RemovedUtc.HasValue;
        var verb = restoring ? "Restore" : "Remove";
        Title = targets.Length == 1 ? $"{verb} entry?" : $"{verb} {targets.Length} entries?";
        Heading.Text = Title;
        ApplyAction.Content = targets.Length == 1 ? $"{verb} entry" : $"{verb} entries";
        ApplyAction.Classes.Set("accent", restoring);
        var selection = targets.Length == 1 ? "this entry" : "these entries";
        Prompt.Text = restoring
            ? $"Return {selection} to Recorded events and History. Archived orchids stay archived."
            : $"Hide {selection} from Activity and History. Your orchids stay in the collection. Restore anytime from Recently removed.";

        if (!restoring)
        {
            var ids = targets.Select(t => t.Event.EventId).ToHashSet();
            var children = plants.Where(p => p.Origin is { } origin && ids.Contains(origin.EventId))
                .Select(p => (p.Id, p.Name)).ToArray();
            if (children.Length > 0)
                ShowChildren(children);
        }
    }

    private void ShowChildren(IReadOnlyList<(long Id, string Name)> children)
    {
        Title = "Division in use";
        Heading.Text = _targets.Length switch
        {
            1 => "No entry was removed",
            2 => "Neither entry was removed",
            _ => "No entries were removed"
        };
        Warning.IsVisible = true;
        Prompt.Text = _targets.Length == 1
            ? "This division must stay in Activity because it is linked to the following child orchids."
            : "A division must stay in Activity while it has linked child orchids. Cancel and uncheck linked divisions to remove other entries.";
        ChildrenList.ItemsSource = children.Select(child => $"{child.Name} #{child.Id}").ToArray();
        ChildrenList.IsVisible = true;
        ApplyAction.IsVisible = false;
        Preview.ScrollToHome();
    }

    private async void ApplyChange(object? sender, RoutedEventArgs e)
    {
        if (!Editor.IsEnabled || !ApplyAction.IsVisible || _targets.Length == 0)
            return;

        Editor.IsEnabled = false;
        Message.Text = "Saving…";
        var saved = false;
        try
        {
            var result = await Task.Run(() => Store.ChangeRemoval(_targets));
            saved = result.Saved;
            if (!saved)
                ShowRefusal(result.Children);
        }
        catch (Exception ex) when (ex is DbException or IOException or UnauthorizedAccessException or FormatException)
        {
            Message.Text = FileLinkException.Guidance(ex) ?? "Nothing was saved. Check access to the data folder and try again.";
        }
        Editor.IsEnabled = true;
        if (saved)
            Close(true);
        else
            (ApplyAction.IsVisible ? ApplyAction : Cancel).Focus(NavigationMethod.Tab);
    }

    private void ShowRefusal(IReadOnlyList<(long Id, string Name)> children)
    {
        Message.Text = null;
        if (children.Count > 0)
            ShowChildren(children);
        else
        {
            Message.Text = "An entry is no longer available as shown. Nothing was saved. Cancel and reopen Activity.";
            ApplyAction.IsVisible = false;
        }
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (!Editor.IsEnabled)
            e.Cancel = true;
    }
}
