using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Xunit;
using static Orchideskit.Tests.Harness.HeadlessCollectionHarness;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    private sealed record CloseAttempt(bool Open, bool Locked, string[] Announcements);

    internal async Task CloseDuringBackupPickerThenCancelAsync()
    {
        var pending = await CloseWhileChoosingDestinationAsync(browseActivity: false);
        AssertProtected(pending, "choosing a destination");
    }

    internal async Task AssertBackupCloseExplanationAsync(bool browseActivity)
    {
        var pending = await CloseWhileChoosingDestinationAsync(browseActivity);
        // Check the notice independently from the lease and window lifetime cases.
        Assert.All(pending, attempt =>
        {
            Assert.Contains(BackupCloseExplanation, attempt.Announcements);
            Assert.True(attempt.Locked);
        });
        Assert.Equal(2, pending.Length);
    }

    private async Task<CloseAttempt[]> CloseWhileChoosingDestinationAsync(bool browseActivity)
    {
        var picker = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var backup = Find<MenuItem>("BackupAction");
        await StartPortableAsync(_ => picker.Task, includePhotos: true, keyboard: false);
        try
        {
            Assert.False(backup.IsEnabled);
            Assert.False(IsMoreEnabled);
            if (browseActivity)
                await OpenActivityAsync();
            return TryClosingTwice();
        }
        finally
        {
            picker.SetResult(null);
            await WaitUntilAsync(() => backup.IsEnabled);
        }
    }

    internal async Task CloseDuringBackupConfirmationThenCancelAsync(string destination)
    {
        var backup = Find<MenuItem>("BackupAction");
        var dialog = await OpenBackupConfirmationAsync(destination);
        var pending = TryClosingTwice();
        if (dialog.IsVisible)
            Click(dialog, VisibleButton(dialog, "Cancel"));
        AssertProtected(pending, "confirming replacement");
        await WaitUntilAsync(() => backup.IsEnabled);
    }

    private async Task<Window> OpenBackupConfirmationAsync(string destination)
    {
        await StartPortableAsync(_ => Task.FromResult<string?>(destination), includePhotos: true, keyboard: false);
        await WaitUntilAsync(() => Window.OwnedWindows.Count > 0 || IsMoreEnabled);
        var dialog = Assert.Single(Window.OwnedWindows);
        dialog.UpdateLayout();
        await WaitUntilAsync(() => dialog.IsLoaded);
        Assert.Contains(destination, VisibleText(dialog));
        Assert.True(VisibleButton(dialog, "Cancel").IsFocused);
        return dialog;
    }

    internal async Task CloseDuringBackupAsync(string destination, bool replace)
    {
        var backup = Find<MenuItem>("BackupAction");
        var message = Find<TextBlock>("Message");
        CloseAttempt[]? pending = null;
        var lockedAtResult = false;
        void ObserveBackup(object? sender, AvaloniaPropertyChangedEventArgs change)
        {
            if (change.Property != TextBlock.TextProperty)
                return;
            // This notification runs synchronously after the choice and before the
            // background copy can publish, even for the smallest real collection.
            if (message.Text == "Backing up collection…")
                pending = TryClosingTwice();
            else if (message.Text == "Backup saved with photos." ||
                message.Text?.StartsWith("Couldn’t back up", StringComparison.Ordinal) == true)
                lockedAtResult = Window.IsVisible && CollectionLocked();
        }

        message.PropertyChanged += ObserveBackup;
        try
        {
            if (replace)
            {
                var dialog = await OpenBackupConfirmationAsync(destination);
                Click(dialog, VisibleButton(dialog, "Replace"));
            }
            else
            {
                await StartPortableAsync(_ => Task.FromResult<string?>(destination), includePhotos: true, keyboard: false);
            }
            // Drain the copy even if Close incorrectly released the window and lease.
            await WaitUntilAsync(() => backup.IsEnabled);
        }
        finally
        {
            message.PropertyChanged -= ObserveBackup;
        }
        AssertProtected(Require(pending), "backing up the collection");
        Assert.True(lockedAtResult, "The collection must remain locked through the backup result.");
    }

    private const string BackupCloseExplanation =
        "Backup in progress. Please close Orchideskit again when it finishes.";

    private CloseAttempt[] TryClosingTwice()
    {
        var attempts = new List<CloseAttempt>();
        while (attempts.Count < 2 && Window.IsVisible)
        {
            Window.Close();
            attempts.Add(new(Window.IsVisible, CollectionLocked(), VisibleAnnouncements()));
        }
        return [.. attempts];
    }

    private string[] VisibleAnnouncements()
    {
        if (!Window.IsVisible)
            return [];
        Window.UpdateLayout();
        var viewport = new Rect(Window.Bounds.Size);
        var messages = new List<string>();
        foreach (var label in Window.GetVisualDescendants().OfType<TextBlock>())
        {
            if (!label.IsEffectivelyVisible || label.Text is not { Length: > 0 } text ||
                label.Bounds.Width <= 0 || label.Bounds.Height <= 0 ||
                label.TranslatePoint(default, Window) is not { } position ||
                !viewport.Contains(new Rect(position, label.Bounds.Size)))
                continue;
            var peer = ControlAutomationPeer.CreatePeerForElement(label);
            if (peer.GetLiveSetting() == AutomationLiveSetting.Polite && peer.GetName() == text)
                messages.Add(text);
        }
        return [.. messages];
    }

    private bool CollectionLocked()
    {
        try
        {
            using var lease = File.Open(DatabasePath + "-lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            return false;
        }
        catch (IOException)
        {
            return true;
        }
    }

    private static void AssertProtected(CloseAttempt[] pending, string phase)
    {
        Assert.All(pending, attempt =>
        {
            Assert.True(attempt.Open, $"Close dismissed the collection while {phase}.");
            Assert.True(attempt.Locked, $"Close released the collection lease while {phase}.");
            Assert.Contains(BackupCloseExplanation, attempt.Announcements);
        });
        Assert.Equal(2, pending.Length);
    }

    internal void AssertBackupCanRetry()
    {
        AssertBackupOutcome(Require(StatusMessage));
        Assert.True(IsMoreEnabled);
        var more = VisibleButton(Window, "More");
        Assert.True(more.IsFocused);
        Assert.Equal(StatusMessage, ControlAutomationPeer.CreatePeerForElement(more).GetHelpText());
    }

    internal void AssertBackupOutcome(string outcome)
    {
        Dispatcher.UIThread.RunJobs();
        Assert.True(Window.IsVisible, "A Close request made during backup must not queue an exit.");
        Assert.True(CollectionLocked());
        var announcements = VisibleAnnouncements();
        Assert.Contains(outcome, announcements);
        Assert.DoesNotContain(BackupCloseExplanation, announcements);
    }

    internal async Task RequireFreshCloseAfterBackupAsync()
    {
        AssertBackupOutcome("Backup saved with photos.");
        await CloseCollection(Window);
        Assert.False(CollectionLocked(), "The lease must be available after the window closes.");
    }
}
