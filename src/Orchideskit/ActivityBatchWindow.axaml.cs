using System.Data.Common;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Orchideskit;

public partial class ActivityBatchWindow : Window
{
    private const string MixedHint = "Multiple values. Leave blank to keep each value.";
    private readonly ActivityEntry[] _targets = [];
    private readonly InitialValue _date;
    private readonly InitialValue _note;
    private readonly InitialValue _fertilizer;
    private ActivityChanges? _preview;

    public required OrchidStore Store { get; init; }

    public ActivityBatchWindow() => InitializeComponent();

    internal ActivityBatchWindow(ActivityEntry[] targets) : this()
    {
        _targets = targets;
        Heading.Text = targets.Length == 1 ? "1 selected entry" : $"{targets.Length} selected entries";
        Targets.ItemsSource = targets;
        _date = SetField(DateInput, targets.Select(t => t.Event.Date));
        _note = SetField(NoteInput, targets.Select(t => t.Event.Note));
        FertilizerFields.IsVisible = targets.All(t => t.Event.Kind == "Fertilizing");
        if (FertilizerFields.IsVisible)
            _fertilizer = SetField(FertilizerInput, targets.Select(t => t.Event.Fertilizer));
    }

    private readonly record struct InitialValue(string? Text, bool Mixed)
    {
        public string? Replacement(TextBox input, CheckBox clear, bool trim = true)
        {
            if (clear.IsChecked == true)
                return Mixed || !string.IsNullOrEmpty(Text) ? "" : null;
            if (string.IsNullOrWhiteSpace(input.Text) || input.Text == Text)
                return null;
            var value = trim ? input.Text.Trim() : input.Text;
            return value == Text ? null : value;
        }
    }

    private static InitialValue SetField(TextBox input, IEnumerable<string?> values)
    {
        var distinct = values.Distinct().Take(2).ToArray();
        if (distinct.Length == 1)
            input.Text = distinct[0];
        else
        {
            input.PlaceholderText = "Multiple values";
            AutomationProperties.SetHelpText(input, MixedHint);
        }
        // Compare with the text as displayed, before trimming or normalizing any replacement.
        return new InitialValue(input.Text, distinct.Length > 1);
    }

    private void StartEditing(object? sender, RoutedEventArgs e) => DateInput.Focus(NavigationMethod.Tab);

    private void PreviewChanges(object? sender, RoutedEventArgs e)
    {
        var date = _date.Replacement(DateInput, ClearDate);
        if (date != "" && !Orchid.IsValidEventDate(date, DateOnly.FromDateTime(DateTime.Today)))
        {
            Message.Text = "Enter a valid date no later than today or leave it blank to keep the saved dates.";
            AutomationProperties.SetHelpText(DateInput, Message.Text);
            DateInput.Focus(NavigationMethod.Tab);
            return;
        }

        AutomationProperties.SetHelpText(DateInput, _date.Mixed ? MixedHint : "");
        var note = _note.Replacement(NoteInput, ClearNote, trim: false);
        var fertilizer = FertilizerFields.IsVisible ? _fertilizer.Replacement(FertilizerInput, ClearFertilizer) : null;
        if (date is null && note is null && fertilizer is null)
        {
            Message.Text = "Choose a new value or select Clear before previewing changes.";
            PreviewAction.Focus(NavigationMethod.Tab);
            return;
        }

        var changes = new ActivityChanges(date, note, fertilizer);
        Summary.Text = Describe(changes);
        ShowPreview(changes, _targets.Select(changes.Apply).ToArray());
        Preview.ScrollToHome();
        Preview.Focus(NavigationMethod.Tab);
    }

    private static string Describe(ActivityChanges changes)
    {
        var lines = new List<string>();
        if (changes.Date is { } date)
            lines.Add(date == "" ? "Clear event date" : $"Event date · {date}");
        if (changes.Fertilizer is { } fertilizer)
            lines.Add(fertilizer == "" ? "Clear fertilizer" : $"Fertilizer · {fertilizer}");
        if (changes.Note is { } note)
            lines.Add(note == "" ? "Clear note" : $"Note · {note}");
        return string.Join("\n\n", lines);
    }

    private void ShowPreview(ActivityChanges? changes, ActivityEntry[] entries)
    {
        _preview = changes;
        Targets.ItemsSource = entries;
        Message.Text = null;
        Fields.IsVisible = changes is null;
        PreviewAction.IsVisible = changes is null;
        Preview.IsVisible = changes is not null;
        ApplyAction.IsVisible = changes is not null;
        BackAction.IsVisible = changes is not null;
    }

    private void BackToDraft(object? sender, RoutedEventArgs e)
    {
        ShowPreview(null, _targets);
        if (!DateInput.Focus(NavigationMethod.Tab))
            ClearDate.Focus(NavigationMethod.Tab);
    }

    private async void ApplyChanges(object? sender, RoutedEventArgs e)
    {
        if (!Editor.IsEnabled || _preview is not { } changes)
            return;

        Editor.IsEnabled = false;
        Message.Text = "Saving…";
        var saved = false;
        try
        {
            saved = await Task.Run(() => Store.CorrectEvents(_targets, changes));
            if (!saved)
                Message.Text = "An entry is no longer available as shown. Nothing was saved. Cancel and reopen Activity.";
        }
        catch (Exception ex) when (ex is DbException or IOException or UnauthorizedAccessException)
        {
            Message.Text = FileLinkException.Guidance(ex) ?? "Nothing was saved. Check access to the data folder and try again.";
        }
        catch (ArgumentException)
        {
            Message.Text = "Nothing was saved. Go back and check the event details, then try again.";
        }
        Editor.IsEnabled = true;
        if (saved)
            Close(changes);
        else
            ApplyAction.Focus(NavigationMethod.Tab);
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (!Editor.IsEnabled)
            e.Cancel = true;
    }

    private void Cancel(object? sender, RoutedEventArgs e) => Close();
}
