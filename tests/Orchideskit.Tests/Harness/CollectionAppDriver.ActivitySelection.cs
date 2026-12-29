using Avalonia.Threading;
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
        ActivateAction(Window, "Edit profile", byKeyboard: false);
        Dispatcher.UIThread.RunJobs();
        Assert.Empty(Window.OwnedWindows);
        ProfileEditor.UpdateLayout();
        Assert.True(ProfileField("name").IsFocused);
        ChangeProfileField("name", name);
        await SaveProfileAsync(byKeyboard: true);
    }
}
