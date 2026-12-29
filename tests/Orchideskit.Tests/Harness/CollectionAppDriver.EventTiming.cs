using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    internal string? AddDraft => Find<TextBox>("NameInput").Text;

    internal void DraftOrchidName(string name)
    {
        OpenAddRowIfHidden().Text = name;
        Window.UpdateLayout();
    }

    internal async Task OpenAndCancelHistoryActionAsync(Orchid plant, string label)
    {
        ActivateAction(Window, label, byKeyboard: false);
        EventDialog.UpdateLayout();
        AssertPlantLabel(EventDialog, plant);
        await CancelEventAsync();
    }

    internal async Task AssertHistoryActionBlockedDuringAddAsync(Orchid plant, string label)
    {
        using var writer = Connection(DatabasePath);
        await writer.OpenAsync();
        using var transaction = await writer.BeginTransactionAsync();
        var saving = ClickAddOrchidAsync();
        try
        {
            Assert.False(IsAddEnabled);
            Assert.Equal("Saving…", StatusMessage);
            Assert.Equal(plant, SelectedOrchid);
            var action = VisibleButton(Window, label);
            action.BringIntoView();
            Window.UpdateLayout();
            AssertInWindow(action);
            var enabled = action.IsEffectivelyEnabled;
            Click(Window, action);
            Assert.Empty(Window.OwnedWindows);
            Assert.False(enabled, $"{label} was still available while saving the new orchid.");
        }
        finally
        {
            // Even when a conflicting editor opened, let the real insert finish before teardown.
            await transaction.RollbackAsync();
            if (Window.OwnedWindows.Count > 0)
            {
                EventDialog.UpdateLayout();
                await CancelEventAsync();
            }
            await saving;
            await WaitForTimelineLoadedAsync();
        }
    }

    internal async Task SaveEventBeforeHistoryRefreshAsync(Orchid? pendingSelection, bool failRefresh)
    {
        var offline = DatabasePath + ".offline";
        try
        {
            await SaveEventDraftAsync(onClosing: () =>
            {
                // The event has committed. Reproduce the selection change an earlier Add
                // could deliver behind the modal before its owner receives the result.
                if (failRefresh)
                {
                    File.Move(DatabasePath, offline);
                    Directory.CreateDirectory(DatabasePath);
                }
                if (pendingSelection is not null)
                    OrchidList.SelectedItem = pendingSelection;
            });
        }
        finally
        {
            if (File.Exists(offline))
            {
                if (Directory.Exists(DatabasePath))
                    Directory.Delete(DatabasePath);
                File.Move(offline, DatabasePath);
            }
        }
    }

    internal void AssertEventReceipt(bool canReview)
    {
        var action = VisibleButton(Window, "Add event");
        Assert.Equal(TimelineMessage ?? "", ControlAutomationPeer.CreatePeerForElement(action).GetHelpText() ?? "");
        var review = Window.GetVisualDescendants().OfType<Button>()
            .Where(b => b.IsEffectivelyVisible && Equals(b.Content, "Review entries"));
        if (canReview)
            Assert.True(Assert.Single(review).IsEffectivelyEnabled);
        else
            Assert.Empty(review);
    }
}
