using System.Data.Common;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Orchideskit;

public partial class EventWindow : Window
{
    public required OrchidStore Store { get; init; }
    public HistoryEntry? Original { get; init; }
    public bool HasChildren { get; init; }
    public bool AllowChildEntry { get; init; } = true;

    public EventWindow() => InitializeComponent();

    private void StartDraft(object? sender, EventArgs e)
    {
        Kind.ItemsSource = HistoryEntry.Kinds;
        if (Original is not null)
        {
            Title = "Edit event";
            Kind.SelectedItem = Original.Kind;
            DateInput.Text = Original.Date;
            FertilizerInput.Text = Original.Fertilizer;
            NoteInput.Text = Original.Note;
        }
        Kind.IsEnabled = !HasChildren;
        if (!AllowChildEntry)
        {
            var guidance = HasChildren ? "You can’t change the type while children are linked. "
                : Original?.Kind == "Division" ? "" : "Save the division first. ";
            DivisionHint.Text = guidance + "To add children, open History and edit this division.";
        }
    }

    private void FocusField(object? sender, RoutedEventArgs e)
    {
        if (HasChildren)
            DateInput.Focus();
        else
            Kind.Focus(NavigationMethod.Tab);
    }

    private void KindChanged(object? sender, SelectionChangedEventArgs e)
    {
        FertilizerFields.IsVisible = Kind.SelectedItem is "Fertilizing";
        DivisionFields.IsVisible = Kind.SelectedItem is "Division" && AllowChildEntry;
        DivisionHint.IsVisible = Kind.SelectedItem is "Division" && !AllowChildEntry;
    }

    private void AddChild(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not Orchid mother)
            return;

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
        var name = new TextBox { Text = mother.Name };
        AutomationProperties.SetName(name, "New child name");
        var remove = new Button { Content = "Remove" };
        Grid.SetColumn(remove, 1);
        remove.Click += (_, _) =>
        {
            ChildNames.Children.Remove(row);
            AddChildButton.Focus(NavigationMethod.Tab);
        };
        row.Children.Add(name);
        row.Children.Add(remove);
        ChildNames.Children.Add(row);
        name.Focus();
        name.SelectAll();
    }

    private async void Save(object? sender, RoutedEventArgs e)
    {
        if (!Entry.IsEnabled || DataContext is not Orchid plant)
            return;

        if (Kind.SelectedItem is not string kind)
        {
            Message.Text = "Choose an event type.";
            Kind.Focus(NavigationMethod.Tab);
            return;
        }
        var date = string.IsNullOrWhiteSpace(DateInput.Text) ? null : DateInput.Text.Trim();
        if (!Orchid.IsValidEventDate(date, DateOnly.FromDateTime(DateTime.Today)))
        {
            Message.Text = "Enter a valid date no later than today or leave it blank.";
            DateInput.Focus();
            return;
        }
        var names = new List<string>();
        if (kind == "Division")
        {
            foreach (var field in ChildNames.Children.OfType<Grid>().SelectMany(row => row.Children.OfType<TextBox>()))
            {
                if (string.IsNullOrWhiteSpace(field.Text))
                {
                    Message.Text = "Enter a child name or remove the empty field.";
                    field.Focus();
                    return;
                }
                names.Add(field.Text);
            }
        }
        var draft = new HistoryEntry(Original?.EventId, kind, date, NoteInput.Text ?? "",
            kind == "Fertilizing" ? FertilizerInput.Text?.Trim() ?? "" : "");
        Entry.IsEnabled = false;
        Message.Text = "Saving…";
        long? id = null;
        try
        {
            id = await Task.Run(() => Store.SaveEvent(plant.Id, draft, names.ToArray()));
            if (id is null)
                Message.Text = $"This event or orchid #{plant.Id} is no longer available. Cancel and reopen your collection.";
        }
        catch (DbException)
        {
            Message.Text = $"Couldn’t save the event for #{plant.Id}. Check access to the data folder and try again.";
        }
        Entry.IsEnabled = true;
        if (id is not null)
            Close(draft with { EventId = id });
        else
            FocusField(sender, e);
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (!Entry.IsEnabled)
            e.Cancel = true;
    }

    private void Cancel(object? sender, RoutedEventArgs e) => Close();
}
