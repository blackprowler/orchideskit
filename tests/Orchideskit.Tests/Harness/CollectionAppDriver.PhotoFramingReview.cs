using Avalonia;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Threading;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    internal async Task RejectOversizedEditAsync()
    {
        await RejectPhotoSaveAsync("try again");
        var warning = Assert.Single(VisibleText(PhotoDialog), text =>
            text.Contains("try again", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("128 MiB", warning, StringComparison.Ordinal);
        Assert.Contains("original", warning, StringComparison.OrdinalIgnoreCase);
    }

    internal async Task CancelDuringCropReadAsync()
    {
        var dialog = PhotoDialog;
        var viewer = SelectedPicture;
        var previous = Require(viewer.Source);
        var details = dialog.GetLogicalDescendants().OfType<Image>().ToArray();

        // Hold the real original lookup as in WhileOriginalPendingAsync. The editor
        // adds its image when the tab opens, before the image has a visible source.
        using var connection = Connection(DatabasePath);
        await connection.OpenAsync();
        using var command = connection.CreateCommand();
        command.CommandText = "BEGIN EXCLUSIVE";
        await command.ExecuteNonQueryAsync();
        SwitchEditTab(crop: true, keyboard: true);
        Assert.Contains(VisibleText(dialog), text => text.Contains("Opening original", StringComparison.OrdinalIgnoreCase));
        Assert.False(PhotoSave(null).IsEffectivelyEnabled);
        Assert.True(VisibleButton(dialog, "Cancel").IsEffectivelyEnabled);
        var crop = Assert.Single(dialog.GetLogicalDescendants().OfType<Image>().Except(details));
        Assert.Null(crop.Source);

        // Observe transient assignments even if the cancelled editor immediately
        // releases the bitmap or the viewer later restores the saved preview.
        var published = new List<string>();
        void Observe(object? sender, AvaloniaPropertyChangedEventArgs change)
        {
            if (change.Property == Image.SourceProperty && change.NewValue is IImage)
                published.Add(ReferenceEquals(sender, crop) ? "crop editor" : "viewer");
        }

        crop.PropertyChanged += Observe;
        viewer.PropertyChanged += Observe;
        try
        {
            CancelCorrection(dialog, keyboard: true);
            await Dispatcher.UIThread.InvokeAsync(Window.UpdateLayout, DispatcherPriority.Background);
            Assert.Empty(Window.OwnedWindows);
            Assert.False(IsMoreEnabled);
            AssertPhotoCloseProtected();
            command.CommandText = "ROLLBACK";
            await command.ExecuteNonQueryAsync();
            await FinishPictureChangeAsync();
            AssertPhotoEditFocused(1);
            Assert.Same(previous, SelectedPicture.Source);
            Assert.Empty(published);
        }
        finally
        {
            crop.PropertyChanged -= Observe;
            viewer.PropertyChanged -= Observe;
        }
    }
}
