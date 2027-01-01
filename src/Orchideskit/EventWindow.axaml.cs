using System.Collections.ObjectModel;
using System.Data.Common;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Orchideskit;

public partial class EventWindow : Window
{
    private readonly ObservableCollection<Orchid>? _recipients;
    private HistoryEntry? _preview;

    public required OrchidStore Store { get; init; }
    public HistoryEntry? Original { get; init; }
    public bool HasChildren { get; init; }
    public bool AddingChildren { get; init; }
    internal bool PreviewRequired { get; init; }
    public IReadOnlyList<Orchid> SavedChildren { get; private set; } = [];
    internal IReadOnlyList<Orchid> SavedRecipients { get; private set; } = [];

    public EventWindow() => InitializeComponent();

    internal EventWindow(IReadOnlyList<Orchid> plants) : this()
    {
        _recipients = new(plants);
        foreach (var plant in plants)
            _photos.Add(plant.Id, []);
        MinWidth = 720;
        Entry.ColumnDefinitions[0].Width = GridLength.Star;
        PlantHeading.IsVisible = false;
        RecipientPanel.IsVisible = true;
        Recipients.ItemsSource = _recipients;
        UpdateRecipients(_recipients.Count);
    }

    private void UpdateRecipients(int count)
    {
        var quantity = SelectionReview.Quantity(count);
        RecipientCount.Text = $"Adding to {quantity}";
        Recipients.Classes.Set("single", count == 1);
        SaveAction.Content = $"Save to {quantity}";
        SaveAction.IsEnabled = count > 0 && _changed.Count == 0;
    }

    private void RemoveRecipient(object? sender, RoutedEventArgs e)
    {
        if (_recipients is not { Count: > 1 } || sender is not Button { IsEffectivelyEnabled: true, DataContext: Orchid plant })
            return;

        var index = _recipients.IndexOf(plant);
        _recipients.RemoveAt(index);
        DiscardRecipientPhotos(plant.Id);
        UpdateRecipients(_recipients.Count);
        var next = Recipients.ContainerFromIndex(Math.Min(index, _recipients.Count - 1));
        if (_recipients.Count == 1 || next?.FindDescendantOfType<Button>()?.Focus(NavigationMethod.Tab) != true)
            FocusField();
    }

    private void StartDraft(object? sender, EventArgs e)
    {
        DraftPhotos.IsVisible = Original is null && _recipients is null;
        if (_recipients is null && DataContext is Orchid plant)
        {
            _photos.Add(plant.Id, []);
            Assignments.ItemsSource = _photos[plant.Id];
        }
        Kind.ItemsSource = HistoryEntry.Kinds;
        if (Original is not null)
        {
            Title = AddingChildren ? "Add child" : "Edit event";
            Kind.SelectedItem = Original.Kind;
            DateInput.Text = Original.Date;
            FertilizerInput.Text = Original.Fertilizer;
            NoteInput.Text = Original.Note;
            if (PreviewRequired)
            {
                SaveAction.Content = "Apply changes";
                ShowPreview(null);
            }
        }
        Kind.IsEnabled = !HasChildren && !AddingChildren;
        if (_recipients is not null)
            DivisionHint.Text = "Save the divisions first. Then choose Add child in each mother’s History.";
        else if (!AddingChildren)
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

    private void PreviewChanges(object? sender, RoutedEventArgs e)
    {
        if (!TryBuildDraft(out var draft, out _))
            return;

        ProposedEvent.Text = $"{draft.Kind} · {draft.DateText}";
        ProposedFertilizer.IsVisible = draft.Fertilizer.Length > 0;
        ProposedFertilizer.Text = $"Fertilizer used · {draft.Fertilizer}";
        FertilizerRemoval.IsVisible = Original?.Fertilizer.Length > 0 && draft.Fertilizer.Length == 0;
        ProposedNote.Text = draft.Note.Length > 0 ? draft.Note : "No note";
        ShowPreview(draft);
        Preview.ScrollToHome();
        Preview.Focus(NavigationMethod.Tab);
    }

    private void BackToDraft(object? sender, RoutedEventArgs e)
    {
        ShowPreview(null);
        FocusField();
    }

    private void ShowPreview(HistoryEntry? draft)
    {
        _preview = draft;
        Message.Text = null;
        Fields.IsVisible = draft is null;
        PreviewAction.IsVisible = draft is null;
        Preview.IsVisible = draft is not null;
        SaveAction.IsVisible = draft is not null;
        BackAction.IsVisible = draft is not null;
    }

    private async void Save(object? sender, RoutedEventArgs e)
    {
        if (!Entry.IsEnabled || !SaveAction.IsEnabled || (_recipients is null && DataContext is not Orchid))
            return;

        // Apply exactly what was previewed, including after a failed attempt.
        var draft = _preview;
        string[] names = [];
        if (draft is null && (PreviewRequired || !TryBuildDraft(out draft, out names)))
            return;

        Entry.IsEnabled = false;
        Message.Text = "Saving…";
        HistoryEntry? saved = null;
        try
        {
            saved = await SaveDraft(draft, names);
        }
        catch (PhotoChangedException error)
        {
            RequireNewSelection(error);
        }
        catch (Exception ex) when (ex is DbException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            Message.Text = FileLinkException.Guidance(ex) ?? SaveFailure();
        }
        catch (ArgumentException)
        {
            Message.Text = "Nothing was saved. Check the event details and selected orchids, then try again.";
        }
        Entry.IsEnabled = true;
        if (saved is not null)
            Close(saved);
        else if (_changed.FirstOrDefault() is { } changed)
            FocusAssignment(changed.Plant, _photos[changed.Plant.Id].IndexOf(changed));
        else if (_preview is not null)
            SaveAction.Focus(NavigationMethod.Tab);
        else
            FocusField();
    }

    private string SaveFailure()
    {
        if (_photos.Values.Any(photos => photos.Count > 0))
            return "Nothing was saved. Check the original photos, folder access and free space, then try again.";
        return DataContext is Orchid plant
            ? $"Couldn’t save the event for #{plant.Id}. Check access to the data folder and try again."
            : "No events were saved. Check access to the data folder and try again.";
    }

    private async Task<HistoryEntry?> SaveDraft(HistoryEntry draft, string[] names)
    {
        if (_recipients is not null)
        {
            var targets = _recipients.ToArray();
            var session = targets.Select(recipient => (recipient.Id, PhotosForSave(recipient.Id))).ToArray();
            var firstId = await Task.Run(() => Store.SaveEventSession(session, draft));
            if (firstId is not null)
            {
                SavedRecipients = targets;
                return draft with { EventId = firstId };
            }
            Message.Text = "An orchid is no longer available. Nothing was saved. Cancel and reopen your collection.";
            return null;
        }

        if (DataContext is not Orchid plant)
            return null;
        var files = PhotosForSave(plant.Id);
        var (id, children) = await Task.Run(() => files.Length == 0
            ? Store.SaveEventWithChildren(plant.Id, draft, names)
            : Store.SaveEventWithPhotos(plant.Id, draft, names, files));
        if (id is null)
        {
            Message.Text = $"This event or orchid #{plant.Id} is no longer available. Cancel and reopen your collection.";
            return null;
        }
        SavedChildren = children;
        return draft with { EventId = id };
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
