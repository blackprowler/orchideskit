using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    internal void AssertEventPhotoActionNames(long id)
    {
        var manager = PhotoDialog;
        AssertManagedIdentity(SelectedCorrectionRow(CorrectionList(manager)), id);
        string[] actions = [MovePicture, ReplacePicture, RemovePicture];
        Assert.All(actions, label =>
        {
            var name = AccessibleName(VisibleButton(manager, label));
            Assert.Contains(label, name, StringComparison.OrdinalIgnoreCase);
            Assert.Equal($"#{id}", Assert.Single(PhotoWords(name), word => word.StartsWith('#')));
        });
    }
}
