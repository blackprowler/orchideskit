using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    internal async Task DismissOpenPhotographedEventAsync()
    {
        if (Window.OwnedWindows.OfType<EventWindow>().SingleOrDefault() is not { } editor)
            return;

        // The review protects the editor, and the editor protects the workspace.
        // Let each owner resume before the collection harness requests Close.
        foreach (var review in editor.OwnedWindows.OfType<ProfilePhotoWindow>().ToArray())
            review.Close(false);
        var entry = Require(editor.FindControl<Control>("Entry"));
        await WaitUntilAsync(() => !editor.IsVisible || entry.IsEnabled);
        if (editor.IsVisible)
            editor.Close();
        await WaitUntilAsync(() => Find<Control>("Workspace").IsEnabled);
    }

    internal async Task RejectChangedPhotoAtMinimumSizeAsync(int index, string nameMarker)
    {
        // Headless ignores top-level resizes after Show. Keep the actual editor content at
        // its minimum client area through the failure, removal, fresh review and retry.
        var editor = EventDialog;
        var body = Assert.IsAssignableFrom<Control>(editor.Content);
        var margin = body.Margin;
        body.Width = editor.MinWidth - margin.Left - margin.Right;
        body.Height = editor.MinHeight - margin.Top - margin.Bottom;
        editor.UpdateLayout();
        Assert.Equal(new Size(body.Width, body.Height), body.Bounds.Size);

        UsePhotoControl(editor, VisibleButton(editor, "Save changes"), keyboard: false);
        await WaitUntilAsync(() => !editor.IsVisible || VisibleButton(editor, "Cancel").IsEffectivelyEnabled);
        Assert.True(editor.IsVisible);
        editor.UpdateLayout();

        var remove = DraftRemovals(editor)[index];
        var fields = Require(remove.FindAncestorOfType<ScrollViewer>());
        Assert.True(fields.Viewport.Height >= remove.Bounds.Height && remove.Bounds.Height > 0,
            $"The draft has {fields.Viewport.Height} DIPs for a {remove.Bounds.Height} DIP removal action.");
        ReachPhotoControl(editor, remove, keyboard: true);
        var message = Require(editor.FindControl<TextBlock>("Message"));
        var text = Require(message.Text);
        Assert.True(message.IsEffectivelyVisible);
        Assert.Contains("changed", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("remove", text, StringComparison.OrdinalIgnoreCase);
        Assert.Matches(@"(?i)\b(choose|select|reselect|pick)\b", text);
        if (!text.Contains(nameMarker, StringComparison.OrdinalIgnoreCase))
            Assert.Matches($@"(?i)\b(photo|picture) #?{index + 1}\b", text);
        var peer = ControlAutomationPeer.CreatePeerForElement(message);
        Assert.Equal(text, peer.GetName());
        Assert.NotEqual(AutomationLiveSetting.Off, peer.GetLiveSetting());
        Assert.DoesNotContain(message.TextLayout.TextLines, line => line.HasCollapsed);
        Assert.True(message.Bounds.Height >= message.TextLayout.Height && message.Bounds.Width >= message.TextLayout.Width);
        var feedback = new Rect(RequireValue(message.TranslatePoint(default, body)), message.Bounds.Size);
        var action = new Rect(RequireValue(remove.TranslatePoint(default, body)), remove.Bounds.Size);
        var available = new Rect(body.Bounds.Size);
        Assert.True(available.Contains(feedback) && available.Contains(action) && !feedback.Intersects(action),
            $"Expected both feedback {feedback} and removal {action} to fit in {available}.");
    }
}
