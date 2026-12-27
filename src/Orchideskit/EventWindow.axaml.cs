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
    public bool AddingChildren { get; init; }
    public IReadOnlyList<Orchid> SavedChildren { get; private set; } = [];

    public EventWindow() => InitializeComponent();

    private void StartDraft(object? sender, EventArgs e)
    {
        Kind.ItemsSource = HistoryEntry.Kinds;
        if (Original is not null)
        {
            Title = AddingChildren ? "Add child" : "Edit event";
            Kind.SelectedItem = Original.Kind;
            DateInput.Text = Original.Date;
            FertilizerInput.Text = Original.Fertilizer;
            NoteInput.Text = Original.Note;
        }
        Kind.IsEnabled = !HasChildren && !AddingChildren;
        if (!AddingChildren)
        {
            var guidance = Original?.Kind == "Division" ? "" : "Save the division first. ";
            if (HasChildren)
                guidance = "You can’t change the type while children are linked. ";
            DivisionHint.Text = guidance + "In History, choose Add child on the saved division.";
        }
    }

    private void StartEditing(object? sender, RoutedEventArgs e)
    {
        if (AddingChildren)
            AddChild(sender, e);
        else
            FocusField();
    }

    private void FocusField()
    {
        if (HasChildren || AddingChildren)
            DateInput.Focus();
        else
            Kind.Focus(NavigationMethod.Tab);
    }

    private void KindChanged(object? sender, SelectionChangedEventArgs e)
    {
        FertilizerFields.IsVisible = Kind.SelectedItem is "Fertilizing";
        DivisionFields.IsVisible = Kind.SelectedItem is "Division" && AddingChildren;
        DivisionHint.IsVisible = Kind.SelectedItem is "Division" && !AddingChildren;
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

        if (!TryBuildDraft(out var draft, out var names))
            return;

        Entry.IsEnabled = false;
        Message.Text = "Saving…";
        long? id = null;
        try
        {
            (id, SavedChildren) = await Task.Run(() => Store.SaveEventWithChildren(plant.Id, draft, names));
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
            FocusField();
    }

    private bool TryBuildDraft(out HistoryEntry draft, out string[] names)
    {
        draft = default!;
        names = [];
        if (Kind.SelectedItem is not string kind)
        {
            Message.Text = "Choose an event type.";
            Kind.Focus(NavigationMethod.Tab);
            return false;
        }
        var date = string.IsNullOrWhiteSpace(DateInput.Text) ? null : DateInput.Text.Trim();
        if (!Orchid.IsValidEventDate(date, DateOnly.FromDateTime(DateTime.Today)))
        {
            Message.Text = "Enter a valid date no later than today or leave it blank.";
            DateInput.Focus();
            return false;
        }
        if (kind == "Division" && !TryCollectChildNames(out names))
            return false;

        var fertilizer = kind == "Fertilizing" ? FertilizerInput.Text?.Trim() ?? "" : "";
        draft = new HistoryEntry(Original?.EventId, kind, date, NoteInput.Text ?? "", fertilizer);
        return true;
    }

    private bool TryCollectChildNames(out string[] names)
    {
        var collected = new List<string>();
        foreach (var field in ChildNames.Children.OfType<Grid>().SelectMany(row => row.Children.OfType<TextBox>()))
        {
            if (string.IsNullOrWhiteSpace(field.Text))
            {
                Message.Text = "Enter a child name or remove the empty field.";
                field.Focus();
                names = [];
                return false;
            }
            collected.Add(field.Text);
        }
        names = [.. collected];
        return true;
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (!Entry.IsEnabled)
            e.Cancel = true;
    }

    private void Cancel(object? sender, RoutedEventArgs e) => Close();
}
