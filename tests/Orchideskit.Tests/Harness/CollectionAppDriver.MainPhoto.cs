using System.Reflection;
using System.Runtime.Loader;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Orchideskit.Tests.Specs.Persistence;
using Xunit;

namespace Orchideskit.Tests.Harness;

// Avalonia 12 caches the first render interface in GlyphRun, beyond the lifetime of a
// HeadlessUnitTestSession. Give the real-pixel cases their own Avalonia and app assemblies
// so the default headless renderer never receives Skia state, or vice versa.
internal sealed class MainPhotoSkia : AssemblyLoadContext
{
    internal MainPhotoSkia() : base(isCollectible: true) { }

    protected override Assembly? Load(AssemblyName assemblyName)
    {
        var name = assemblyName.Name;
        if (name is "Orchideskit" or "Avalonia" || name?.StartsWith("Avalonia.", StringComparison.Ordinal) == true)
            return LoadFromAssemblyPath(Default.LoadFromAssemblyName(assemblyName).Location);
        return null;
    }

    internal static Task RunAsync(Func<Task> scenario) => RunIsolatedAsync(scenario, run => run());

    internal static Task RunAsync(Func<bool, Task> scenario, bool main) =>
        RunIsolatedAsync(scenario, run => run(main));

    internal Task InvokeAsync(Func<Task> scenario) => RunIsolatedAsync(scenario, run => run(), this);

    internal Task InvokeAsync(Func<bool, Task> scenario, bool value) =>
        RunIsolatedAsync(scenario, run => run(value), this);

    // Only the minimum-size sidebar cases need Skia text metrics. Resolve the
    // entry point inside the scenario so its type belongs to the isolated assembly.
    internal Task RunSidebarLayoutAsync(Func<int, int, bool, bool, Task> scenario, int width, int height, bool dark) =>
        (width, height) == (720, 600)
            ? RunIsolatedAsync(scenario, run => run(width, height, dark, true), this)
            : scenario(width, height, dark, false);

    private static async Task RunIsolatedAsync<T>(T scenario, Func<T, Task> execute, MainPhotoSkia? shared = null)
        where T : Delegate
    {
        var context = shared ?? new MainPhotoSkia();
        try
        {
            using var scope = context.EnterContextualReflection();
            // Rebind the same static scenario in the identical test binary. Only framework
            // delegate types cross the boundary, and failures propagate directly to xUnit.
            var suite = context.LoadFromAssemblyPath(typeof(MainPhotoSkia).Assembly.Location);
            var method = Assert.IsAssignableFrom<MethodInfo>(suite.ManifestModule.ResolveMethod(scenario.Method.MetadataToken));
            await execute(method.CreateDelegate<T>());
        }
        finally
        {
            // A fixture owns its shared renderer until the last scenario finishes.
            if (shared is null)
                context.Unload();
        }
    }
}

public sealed partial class CollectionAppDriver
{
    private const string MainLabel = "Main photo";
    private const string ChooseMain = "Set as main photo";
    private const string ReplacePicture = "Replace photo";
    private const string RemovePicture = "Remove photo";
    private const string BackToProfile = "Back to profile";

    private static IEnumerable<Button> PhotoButtons(Control scope, string label) =>
        scope.GetVisualDescendants().OfType<Button>().Where(button => button.IsEffectivelyVisible &&
            button.Content is string text && (text == label || text.StartsWith(label + " (", StringComparison.Ordinal)));

    private IEnumerable<Button> ViewPhotoButtons => PhotoButtons(Find<Control>("ProfileFields"), "View photos");

    private async Task<Button> ViewPhotosActionAsync()
    {
        // The old inline album is also a completed load. Report the missing action at Red.
        await WaitUntilAsync(() => ViewPhotoButtons.Any() || NamedLists(Window, "Profile photos").Any());
        Window.UpdateLayout();
        var view = Assert.Single(ViewPhotoButtons);
        Assert.Contains("View photos", AccessibleName(view), StringComparison.OrdinalIgnoreCase);
        Assert.True(view.IsEffectivelyEnabled);
        Assert.True(AddPhotos.IsEffectivelyEnabled);
        Assert.Empty(NamedLists(Window, "Profile photos"));
        return view;
    }

    private IEnumerable<Image> SavedProfilePictures => ProfilePhotoScope.GetVisualDescendants().OfType<Image>()
        .Where(image => image.IsEffectivelyVisible && image.Source is not null);

    internal async Task AssertWaitingForMainAsync()
    {
        await ViewPhotosActionAsync();
        Assert.Empty(SavedProfilePictures);
        Assert.True(HoldsCollectionLease);
    }

    private async Task<Image> CurrentMainPictureAsync()
    {
        await ViewPhotosActionAsync();
        await WaitUntilAsync(() => SavedProfilePictures.Any());
        Window.UpdateLayout();
        return Assert.Single(SavedProfilePictures);
    }

    // In the Skia session, inspect the displayed source itself. An updated database row or
    // accessible label alone cannot distinguish stale pixels after a same-ID replacement.
    internal async Task AssertMainPixelsAsync(int width, int height, string quadrants) =>
        AssertDisplayedPicture(await CurrentMainPictureAsync(), width, height, quadrants);

    internal async Task AssertAlbumPixelsAsync(long id, int width, int height, string quadrants)
    {
        Assert.Equal(id, SelectedPhotoId);
        AssertDisplayedPicture(await SelectedPreviewAsync(), width, height, quadrants);
    }

    private void AssertDisplayedPicture(Image image, int width, int height, string quadrants)
    {
        var displayed = Assert.IsAssignableFrom<Bitmap>(image.Source);
        var path = Path.Combine(DataDirectory, "displayed.png");
        displayed.Save(path, PngBitmapEncoderOptions.Default);
        try
        {
            PhotoFileImages.AssertPicture(path, width, height, quadrants);
        }
        finally
        {
            File.Delete(path);
        }
    }

    internal async Task AssertMainLayoutAsync()
    {
        var picture = await CurrentMainPictureAsync();
        // Uniform images may occupy only part of the square in one dimension.
        var frames = picture.GetVisualAncestors().OfType<Control>().Prepend(picture);
        var frame = Require(frames.FirstOrDefault(control => control.Bounds.Width > WindowBounds(AddPhotos).Height * 3 &&
            control.Bounds.Size == new Size(control.Bounds.Width, control.Bounds.Width)));
        var square = WindowBounds(frame);
        var heading = WindowBounds(Find<Control>("ProfileHeading"));
        var actions = WindowBounds(Find<Control>("ProfileActions"));
        var view = WindowBounds(Assert.Single(ViewPhotoButtons));
        Assert.True(square.Right <= heading.Left && Math.Abs(square.Top - heading.Top) <= 1,
            $"Expected the square {square} beside the top of the heading {heading}.");
        Assert.True(actions.Top >= heading.Bottom && view.Top >= actions.Bottom);
        Assert.False(square.Intersects(actions));
        Assert.False(square.Intersects(view));
        Assert.True(picture.Stretch is Stretch.Uniform or Stretch.UniformToFill);
        Assert.Equal(0, ProfileViewer.ScrollBarMaximum.X);
        AssertPlantLabel(ProfileViewer, Require(SelectedOrchid));
    }

    internal async Task AssertProfileSproutAsync()
    {
        if (PhotoButtons(Window, BackToProfile).Any())
            UsePhotoControl(Window, VisibleButton(Window, BackToProfile), keyboard: true);
        await WaitUntilAsync(() => PhotoButtons(ProfilePhotoScope, "Add photos").Any(button => button.IsEffectivelyEnabled));
        Window.UpdateLayout();
        Assert.Empty(SavedProfilePictures);
        Assert.Contains(ProfileViewer.GetVisualDescendants().OfType<Control>(), control =>
            control.IsEffectivelyVisible && control.Bounds.Width > 0 && control.Bounds.Height > 0 &&
            IsEmptyPhoto(AccessibleName(control)));
    }

    private static bool IsEmptyPhoto(string name) => name.Contains("no profile photo", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("no main photo", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("no photo", StringComparison.OrdinalIgnoreCase);

    internal async Task AssertCompactEmptyProfileAsync()
    {
        await WaitUntilAsync(() => NamedLists(Window, "Profile photos").Any() || ViewPhotoButtons.Any() ||
            ProfileViewer.GetVisualDescendants().OfType<Control>().Any(control =>
                control.IsEffectivelyVisible && IsEmptyPhoto(AccessibleName(control))));
        await AssertProfileSproutAsync();
        AssertEmptyProfileAlbum();
        Assert.Empty(ViewPhotoButtons);
        Assert.Empty(NamedLists(Window, "Profile photos"));
        AssertPlantLabel(ProfileViewer, Require(SelectedOrchid));
        // The empty state should not reserve the large frame checked in AssertMainLayoutAsync.
        var limit = WindowBounds(AddPhotos).Height * 3;
        var sprout = Assert.Single(ProfileViewer.GetVisualDescendants().OfType<Control>(), control =>
            control.IsEffectivelyVisible && IsEmptyPhoto(AccessibleName(control)));
        AssertInWindow(sprout);
        Assert.True(sprout.Bounds.Width <= limit && sprout.Bounds.Height <= limit);
        Assert.DoesNotContain(sprout.GetVisualAncestors().OfType<Control>(), control =>
            control.Bounds.Width > limit && control.Bounds.Size == new Size(control.Bounds.Width, control.Bounds.Width));
    }

    internal async Task OpenProfileAlbumAsync(long main, long[] order, bool keyboard = false)
    {
        await EnterProfileAlbumAsync(keyboard);
        await AssertProfileAlbumAsync(main, order);
    }

    // The dated list and commands are available before the first image arrives.
    internal async Task EnterProfileAlbumAsync(bool keyboard)
    {
        var plant = Require(SelectedOrchid);
        var view = await ViewPhotosActionAsync();
        UsePhotoControl(Window, view, keyboard);
        await WaitUntilAsync(() => NamedLists(Window, "Profile photos").Any());
        Window.UpdateLayout();
        Assert.Empty(Window.OwnedWindows);
        Assert.True(OrchidList.IsEffectivelyVisible);
        Assert.Equal(plant, SelectedOrchid);
        AssertPlantLabel(Find<Control>("ProfileSurface"), plant);
        var back = VisibleButton(Window, BackToProfile);
        Assert.True(back.IsEffectivelyEnabled);
        Assert.True(back.IsFocused);
        AssertFullyVisible(back, ProfileViewer);
        Assert.True(AddPhotos.IsEffectivelyEnabled);
    }

    private Button PhotoCommand(long id, string label)
    {
        Assert.Equal(id, SelectedPhotoId);
        var action = VisibleButton(ProfileViewer, label);
        Assert.Contains(label, AccessibleName(action), StringComparison.OrdinalIgnoreCase);
        Assert.Contains($"#{id}", PhotoWords(AccessibleName(action)));
        return action;
    }

    internal async Task AssertProfileAlbumAsync(long main, params long[] order)
    {
        await WaitForDiaryAsync(order.Length);
        Assert.Contains(main, order);
        var startingIndex = DiaryDates.SelectedIndex;
        for (var index = 0; index < order.Length; index++)
        {
            var id = order[index];
            SelectDiaryIndex(index, keyboard: true);
            Assert.Equal(id, SelectedPhotoId);
            AssertDiaryActions(id, id == main);
            await SelectedPreviewAsync();
        }
        SelectDiaryIndex(startingIndex, keyboard: true);
        await SelectedPreviewAsync();
    }

    internal async Task ChooseMainAsync(long id, bool keyboard = false)
    {
        SelectDiaryPhoto(id, keyboard);
        UsePhotoControl(Window, PhotoCommand(id, ChooseMain), keyboard);
        await WaitUntilAsync(() => IsMoreEnabled);
        Window.UpdateLayout();
        AssertDiaryActions(id, main: true);
        Assert.True(PhotoCommand(id, "Edit photo").IsFocused);
    }

    internal async Task ReturnToProfileAsync(bool keyboard = false)
    {
        var plant = Require(SelectedOrchid);
        UsePhotoControl(Window, VisibleButton(Window, BackToProfile), keyboard);
        await WaitUntilAsync(() => ViewPhotoButtons.Any(button => button.IsFocused));
        var view = await ViewPhotosActionAsync();
        AssertFullyVisible(view, ProfileViewer);
        Assert.Equal(plant, SelectedOrchid);
    }

    internal async Task VisitMainAlbumAsync(bool keyboard, long main, long[] order)
    {
        var view = await ViewPhotosActionAsync();
        ReachPhotoControl(Window, view, keyboard);
        var offset = ProfileViewer.Offset;
        Assert.True(offset.Y > 0);
        await OpenProfileAlbumAsync(main, order, keyboard);
        await ReviewPhotoRemovalAsync(main, keyboard);
        await CancelPictureChangeAsync(main, replace: false, keyboard);
        await ReturnToProfileAsync(keyboard);
        Assert.Equal(offset, ProfileViewer.Offset);
        if (keyboard)
        {
            await EnterProfileAlbumAsync(keyboard: true);
            // Escape can restore a cached main image while the newly opened first
            // picture still has the database open for reading.
            await SelectedPreviewAsync();
            await EscapeDiaryAsync();
            Assert.Equal(offset, ProfileViewer.Offset);
        }
        Assert.Equal("Vanda", Find<TextBox>("SearchInput").Text);
        Assert.Equal(5L, SelectedOrchid?.Id);
    }
}
