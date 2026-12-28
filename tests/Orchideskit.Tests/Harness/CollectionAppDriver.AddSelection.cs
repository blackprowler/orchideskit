using Avalonia.Controls;
using Xunit;
using static Orchideskit.Tests.Harness.HeadlessCollectionHarness;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    internal bool AddNameFocused => Find<TextBox>("NameInput").IsFocused;

    internal void AssertSelectedProfile(Orchid plant)
    {
        AssertSavedRow(plant);
        AssertPlantLabel(Find<Control>("ProfileHeading"), plant);
        Assert.True(VisibleButton(Window, "Edit profile").IsEffectivelyEnabled);
    }

    internal Task ClickAddOrchidAsync() =>
        WaitForAdd(Find<TextBox>("NameInput"), () => Click(Window, VisibleButton(Window, "Add orchid")));
}
