using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Xunit;
using static Orchideskit.Tests.Harness.HeadlessCollectionHarness;

namespace Orchideskit.Tests;

public sealed partial class CollectionWindowTests
{
    private static async Task SelectFirstProfile(MainWindow window)
    {
        await WaitForFeedback(window, window.Show);
        window.UpdateLayout();
        Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromIndex(0)!);
        Press(window, PhysicalKey.Enter);
    }

    private static async Task<ProfileEditor> OpenProfileEditor(MainWindow window)
    {
        await SelectFirstProfile(window);
        return ClickEditProfile(window);
    }

    private static async Task<Window> OpenProfileEditor(MainWindow window, string action)
    {
        await SelectFirstProfile(window);
        return ClickProfileButton(window, action);
    }

    private static ProfileEditor ClickEditProfile(MainWindow window)
    {
        Click(window, VisibleButton(window, "Edit profile"));
        return ProfilePane(window);
    }

    private static ProfileEditor OpenProfileFromDivider(MainWindow window, Orchid plant, params string[] savedText)
    {
        window.UpdateLayout();
        var list = window.FindControl<ListBox>("OrchidList")!;
        list.SelectedItem = plant;
        list.ContainerFromItem(plant)!.Focus(NavigationMethod.Tab);
        Press(window, PhysicalKey.Tab);
        Assert.True(window.FindControl<Thumb>("Divider")!.IsFocused);
        Press(window, PhysicalKey.Tab);
        foreach (var value in savedText)
            Assert.Contains(value, ProfileText(window));
        return EnterProfileEditor(window);
    }

    private static ProfileEditor EnterProfileEditor(MainWindow window)
    {
        Assert.True(VisibleButton(window, "Edit profile").IsFocused);
        Press(window, PhysicalKey.Enter);
        return ProfilePane(window);
    }

    private static ProfileEditor ProfilePane(MainWindow window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Assert.True(window.IsVisible);
        Assert.Empty(window.OwnedWindows);
        var profile = window.FindControl<ScrollViewer>("Profile")!;
        var editor = Assert.Single(profile.GetVisualDescendants().OfType<ProfileEditor>());
        Assert.True(editor.IsEffectivelyVisible);
        Assert.False(window.FindControl<Grid>("ProfileContent")!.IsEffectivelyVisible);
        return editor;
    }

    private static void AssertEditingSavedProfile(MainWindow window, Orchid plant)
    {
        var list = window.FindControl<ListBox>("OrchidList")!;
        Assert.True(list.IsEffectivelyVisible);
        Assert.Equal(plant, list.SelectedItem);
        var editor = ProfilePane(window);
        Assert.Equal(plant, editor.DataContext);
        var labels = editor.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible);
        Assert.Contains(labels, t => t.Text == plant.Name);
        Assert.Single(labels, t => t.Text == $"#{plant.Id}");
    }

    private static Task SaveName(ProfileEditor editor, string name)
    {
        editor.FindControl<TextBox>("NameInput")!.Text = name;
        return SaveProfile(editor);
    }

    private static Task SaveProfile(ProfileEditor editor)
    {
        TabTo(Assert.IsType<MainWindow>(TopLevel.GetTopLevel(editor)), VisibleButton(editor, "Save changes"));
        return SubmitProfile(editor);
    }

    private static async Task SubmitProfile(ProfileEditor editor, Button? click = null)
    {
        var window = Assert.IsType<MainWindow>(TopLevel.GetTopLevel(editor));
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        editor.DetachedFromVisualTree += (_, _) => closed.TrySetResult();
        if (click is null)
            Press(window, PhysicalKey.Enter);
        else
            Click(window, click);
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await Task.Yield();
        window.UpdateLayout();
        Assert.Null(TopLevel.GetTopLevel(editor));
        Assert.True(window.IsVisible);
    }
}
