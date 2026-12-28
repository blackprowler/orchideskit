using System.Data.Common;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Orchideskit;

public partial class EventRemovalWindow : Window
{
    public required OrchidStore Store { get; init; }

    public EventRemovalWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => Cancel.Focus(NavigationMethod.Tab);
        Cancel.Click += (_, _) => Close(false);
    }

    internal EventRemovalWindow(ActivityEntry entry, IEnumerable<Orchid> plants) : this()
    {
        DataContext = entry;
        var restoring = entry.RemovedUtc.HasValue;
        Title = restoring ? "Restore entry?" : "Remove entry?";
        Heading.Text = Title;
        Recording.Text = ActivityRow.RecordingText(entry);
        ApplyAction.Content = restoring ? "Restore entry" : "Remove entry";
        ApplyAction.Classes.Set("accent", restoring);
        Prompt.Text = restoring
            ? "Return this entry to Recorded events and the orchid’s History. The orchid’s archive status stays the same."
            : "Hide this entry from Activity and History. The orchid stays in your collection. You can restore the entry anytime from Recently removed.";

        if (!restoring && entry.Event.EventId is long eventId)
        {
            var children = plants.Where(p => p.Origin?.EventId == eventId).Select(p => (p.Id, p.Name)).ToArray();
            if (children.Length > 0)
                ShowChildren(children);
        }
    }

    private void ShowChildren(IReadOnlyList<(long Id, string Name)> children)
    {
        Title = "Division in use";
        Heading.Text = Title;
        Warning.IsVisible = true;
        Prompt.Text = "No entry was removed. This division is linked to the following child orchids.";
        ChildrenList.ItemsSource = children.Select(child => $"{child.Name} #{child.Id}").ToArray();
        ChildrenList.IsVisible = true;
        ApplyAction.IsVisible = false;
        Preview.ScrollToHome();
    }

    private async void ApplyChange(object? sender, RoutedEventArgs e)
    {
        if (!Editor.IsEnabled || !ApplyAction.IsVisible || DataContext is not ActivityEntry entry)
            return;

        Editor.IsEnabled = false;
        Message.Text = "Saving…";
        var saved = false;
        try
        {
            var result = await Task.Run(() => Store.ChangeRemoval(entry));
            saved = result.Saved;
            if (!saved)
                ShowRefusal(result.Children);
        }
        catch (Exception ex) when (ex is DbException or IOException or UnauthorizedAccessException or FormatException)
        {
            Message.Text = "Nothing was saved. Check access to the data folder and try again.";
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
            Message.Text = "This entry is no longer available as shown. Cancel and reopen Activity.";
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
