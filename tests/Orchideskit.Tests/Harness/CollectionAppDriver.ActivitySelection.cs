using Avalonia.Controls;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    public void ResumeOrchidSelection() => Click(Window, VisibleButton(Window, "Resume selection"));

    public void AssertSelectionReviewInOrder(params Orchid[] expected)
    {
        AssertSelectionReview(expected);
        var review = Assert.Single(NamedLists(Window, "Selected orchids"));
        for (var index = 0; index < expected.Length; index++)
            AssertPlantLabel(Require(review.ContainerFromIndex(index)), expected[index]);
    }

    public async Task RenameSelectedAsync(string name)
    {
        var edit = VisibleButton(Window, "Edit details");
        Click(Window, edit);
        var menu = Assert.IsType<MenuFlyout>(edit.Flyout);
        var rename = Assert.Single(menu.Items.Cast<MenuItem>(), item => Equals(item.Header, "Rename"));
        var popup = Require(TopLevel.GetTopLevel(rename));
        popup.UpdateLayout();
        Click(popup, rename);

        var dialog = Assert.Single(Window.OwnedWindows);
        dialog.UpdateLayout();
        var input = Require(dialog.FindControl<TextBox>("NameInput"));
        input.Text = name;
        input.Focus();
        await SubmitDialogAsync(dialog);
        await WaitForTimelineLoadedAsync();
    }
}
