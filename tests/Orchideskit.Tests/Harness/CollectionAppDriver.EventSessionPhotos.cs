using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    internal void UseSessionTheme(bool dark)
    {
        Require(Application.Current).RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        EnlargeProfileText();
    }

    internal void BeginPhotoSession(HistoryEntry draft, Orchid[] plants, bool keyboard = false)
    {
        InstallEventPhotoPicker();
        BeginOrchidSelection(keyboard);
        if (keyboard)
        {
            Search(plants[0].Name);
            TabFromSearchToFilteredResults();
            foreach (var plant in plants)
            {
                Assert.True(ChoiceFocused(plant));
                ToggleFocusedChoice();
                MoveChoiceDown();
            }
        }
        else
        {
            foreach (var plant in plants)
                ClickChoice(plant);
        }
        AssertSelectionReview(plants);
        OpenSelectionEvent(plants.Length, keyboard);
        AssertRecipients(plants);
        FillSession(draft);
    }

    private Control RecipientRow(Orchid plant)
    {
        var recipients = Assert.Single(NamedLists(EventDialog, "Event recipients"));
        var row = Assert.Single(recipients.GetRealizedContainers(), item => HasId(item, plant.Id));
        AssertPlantLabel(row, plant);
        return row;
    }

    private static void AssertRecipientAction(Button action, Orchid plant, string label)
    {
        var name = AccessibleName(action);
        Assert.Contains(label, name, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(plant.Name, name, StringComparison.Ordinal);
        Assert.Matches($@"(#|ID ){plant.Id}\b", name);
        Assert.True(action.IsEffectivelyEnabled);
    }

    internal void AssertRecipientPhotos(Orchid plant, params string[] paths)
    {
        EventDialog.UpdateLayout();
        var row = RecipientRow(plant);
        AssertRecipientAction(VisibleButton(row, "Add photos"), plant, "Add photos");
        var count = paths.Length switch
        {
            0 => "No photos",
            1 => "1 photo",
            _ => $"{paths.Length} photos"
        };
        var labels = VisibleText(row);
        Assert.Contains(labels, label => label == count || label == $"{count} in this draft");
        Assert.Equal(paths.Length, EventPictures(row).Length);
        var remove = PhotoButtons(row, "Remove from draft").ToArray();
        Assert.Equal(paths.Length, remove.Length);
        Assert.Distinct(remove.Select(AccessibleName));
        Assert.All(remove, action => AssertRecipientAction(action, plant, "Remove from draft"));
        foreach (var path in paths)
            Assert.Contains(Path.GetFileName(path), labels);
        AssertInsideDialog(EventDialog, VisibleButton(EventDialog, "Cancel"));
        var recipients = Assert.Single(NamedLists(EventDialog, "Event recipients"));
        AssertInsideDialog(EventDialog, SessionSaveButton(recipients.ItemCount));
    }

    internal Task ReviewRecipientAsync(Orchid plant, string[] paths, bool keyboard = false) =>
        ChooseEventFilesAsync(null, paths, keyboard, plant);

    internal async Task AcceptRecipientPhotosAsync(Orchid plant, bool keyboard, params string[] paths)
    {
        await FinishEventReviewAsync(paths.Length, keyboard);
        await WaitUntilAsync(() => VisibleButton(RecipientRow(plant), "Add photos").IsEffectivelyEnabled);
        AssertRecipientPhotos(plant, paths);
    }

    internal async Task AttachRecipientAsync(Orchid plant, string path, string caption, bool keyboard = false)
    {
        await ReviewRecipientAsync(plant, [path], keyboard);
        AssertNoEventRepeat(path);
        CaptionEventFile(path, caption);
        await AcceptRecipientPhotosAsync(plant, keyboard, path);
        Assert.Contains(caption, VisibleText(RecipientRow(plant)));
    }

    internal async Task CancelRecipientReviewAsync(Orchid plant, string repeat, bool keyboard)
    {
        var action = VisibleButton(RecipientRow(plant), "Add photos");
        ReachPhotoControl(EventDialog, action, keyboard);
        var viewer = Require(action.FindAncestorOfType<ScrollViewer>());
        var position = viewer.Offset;
        Assert.True(position.Y > 0);
        await ReviewRecipientAsync(plant, [], keyboard);
        Assert.Equal(position, viewer.Offset);
        await ReviewRecipientAsync(plant, [repeat], keyboard);
        AssertEventRepeat(repeat, include: false);
        await FinishEventReviewAsync(0, keyboard);
        await WaitUntilAsync(() => action.IsFocused);
        EventDialog.UpdateLayout();
        AssertFullyVisible(action, viewer);
        Assert.Equal(position, viewer.Offset);
    }

    internal void AssertRecipientTabOrder(Orchid plant)
    {
        Assert.Equal(Window.ActualThemeVariant, EventDialog.ActualThemeVariant);
        var row = RecipientRow(plant);
        var viewer = Require(row.FindAncestorOfType<ScrollViewer>());
        var remove = VisibleButton(row, "Remove");
        var add = VisibleButton(row, "Add photos");
        ReachPhotoControl(EventDialog, remove, keyboard: true);
        foreach (var action in PhotoButtons(row, "Remove from draft").Prepend(add))
        {
            Press(EventDialog, PhysicalKey.Tab);
            Assert.Same(action, EventDialog.FocusManager?.GetFocusedElement());
            AssertFullyVisible(action, viewer);
            Assert.Equal(0, viewer.ScrollBarMaximum.X);
        }
    }

    internal void RemoveRecipientPhoto(Orchid plant, int index, bool keyboard)
    {
        var row = RecipientRow(plant);
        UsePhotoControl(EventDialog, PhotoButtons(row, "Remove from draft").ElementAt(index), keyboard);
        var focused = Assert.Single(PhotoButtons(row, "Remove from draft").Append(VisibleButton(row, "Add photos")),
            button => button.IsFocused);
        AssertFullyVisible(focused, Require(row.FindAncestorOfType<ScrollViewer>()));
    }

    internal async Task RejectChangedRecipientPhotoAsync(int count, string path)
    {
        var editor = EventDialog;
        var save = SessionSaveButton(count);
        UsePhotoControl(editor, save, keyboard: false);
        await WaitUntilAsync(() => !editor.IsVisible || VisibleButton(editor, "Cancel").IsEffectivelyEnabled);
        Assert.True(editor.IsVisible);
        Assert.False(save.IsEffectivelyEnabled);
        var message = Require(editor.FindControl<TextBlock>("Message"));
        Assert.Contains(Path.GetFileName(path), message.Text, StringComparison.Ordinal);
        Assert.Contains("changed", message.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("choose", message.Text, StringComparison.OrdinalIgnoreCase);
        Assert.NotEqual(AutomationLiveSetting.Off, ControlAutomationPeer.CreatePeerForElement(message).GetLiveSetting());
        AssertInsideDialog(editor, message);
    }

    // Keep a real reader open until every original is published. Only SQLite's COMMIT is blocked.
    internal async Task<(string Path, byte[] Bytes)[]> CaptureSessionImportAsync(int recipients, int pictures)
    {
        var root = DatabasePath + ".files";
        var originals = OriginalsFor(DatabasePath);
        var expected = Files(originals).Length + pictures;
        using var reader = Connection(DatabasePath);
        await reader.OpenAsync();
        using var transaction = reader.BeginTransaction(deferred: true);
        using var query = reader.CreateCommand();
        query.Transaction = transaction;
        query.CommandText = "SELECT count(*) FROM events;";
        await query.ExecuteScalarAsync();
        var saving = SaveSessionAsync(recipients);
        try
        {
            RepeatSaveWhilePending(recipients);
            await WaitUntilAsync(() => saving.IsCompleted ||
                (File.Exists(DatabasePath + "-journal") && Files(originals).Length == expected));
            Assert.False(saving.IsCompleted, "All recipients' originals must be in place before COMMIT.");
            Assert.True(HoldsCollectionLease);
            var files = Require(CaptureStagedFiles(root));
            Assert.Single(files, file => file.Path.EndsWith(".import", StringComparison.Ordinal));
            return files;
        }
        finally
        {
            await transaction.RollbackAsync();
            await saving;
        }
    }
}
