using System.Collections.ObjectModel;
using System.Data.Common;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;

namespace Orchideskit;

internal sealed record DraftPhoto(int Number, PhotoImport File, Bitmap Picture)
{
    // Keep the full name in the scrolling draft and the fixed feedback short enough
    // to leave room for the removal action at the minimum window size.
    private string FileName => Path.GetFileName(File.Path).ReplaceLineEndings(" ");
    private bool UseNumber => FileName.Length > 32 || FileName.Any(char.IsControl);
    public string Name => UseNumber ? $"Photo {Number} · {FileName}" : FileName;
    public string RemoveLabel => $"Remove from draft, photo {Number}, {FileName}";
    internal string FeedbackName => UseNumber ? $"Photo {Number}" : $"“{FileName}”";
}

public partial class EventWindow
{
    private readonly ObservableCollection<DraftPhoto> _photos = [];
    private readonly HashSet<DraftPhoto> _changed = [];
    private int _nextPhoto;

    internal Func<FilePickerOpenOptions, Task<string[]>>? PickPhotoPaths { get; init; }

    private async void AddPhotos(object? sender, RoutedEventArgs e)
    {
        if (!AddPhotosAction.IsEffectivelyEnabled || !DraftPhotos.IsVisible || DataContext is not Orchid plant)
            return;

        var position = Fields.Offset;
        var feedback = Message.Text;
        Entry.IsEnabled = false;
        try
        {
            Message.Text = "Choosing photos…";
            var paths = await PhotoPicker.Choose(this, PickPhotoPaths, "Add event photos");
            if (paths.Length == 0)
                return;

            Message.Text = "Checking photos…";
            var pending = _photos.Select(photo => photo.File.Digest!).ToArray();
            var selection = await Task.Run(() => Store.ReviewEventPhotos(plant.Id, paths, pending));
            var review = new ProfilePhotoWindow(plant, selection, forDraft: true) { Store = Store };
            if (!await review.ShowReview(this))
                return;

            foreach (var (file, picture) in review.Accepted)
                _photos.Add(new DraftPhoto(++_nextPhoto, file, picture));
            UpdatePhotoCount();
            feedback = ChangedFileMessage();
        }
        catch (Exception error) when (error is DbException or IOException or UnauthorizedAccessException or
            NotSupportedException or ArgumentException or InvalidOperationException)
        {
            feedback = FileLinkException.Guidance(error) ??
                "Couldn’t open the photos. Check file access and try again.";
        }
        finally
        {
            Message.Text = feedback;
            Entry.IsEnabled = true;
            Fields.UpdateLayout();
            Fields.Offset = position;
            AddPhotosAction.Focus(NavigationMethod.Tab);
            AddPhotosAction.BringIntoView();
        }
    }

    private void RequireNewSelection(PhotoChangedException error)
    {
        _changed.UnionWith(_photos.Where(photo => photo.File.Digest == error.ReviewedDigest &&
            CollectionFiles.SamePath(Path.GetFullPath(photo.File.Path), error.SourcePath)));
        SaveAction.IsEnabled = _changed.Count == 0;
        Message.Text = ChangedFileMessage("A photo");
    }

    private string? ChangedFileMessage(string? fallback = null) =>
        (_changed.FirstOrDefault()?.FeedbackName ?? fallback) is { } name
            ? $"{name} changed after review. Remove it from the draft and choose it again."
            : null;

    private void UpdatePhotoCount() => DraftCount.Text = _photos.Count switch
    {
        0 => null,
        1 => "1 photo in this draft",
        var count => $"{count} photos in this draft"
    };

    private void RemoveDraftPhoto(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { IsEffectivelyEnabled: true, DataContext: DraftPhoto photo })
            return;

        var index = _photos.IndexOf(photo);
        if (index < 0)
            return;
        _photos.RemoveAt(index);
        photo.Picture.Dispose();
        _changed.Remove(photo);
        UpdatePhotoCount();
        SaveAction.IsEnabled = _changed.Count == 0;
        Message.Text = ChangedFileMessage();
        FocusAssignment(Math.Min(index, _photos.Count - 1));
    }

    private void FocusAssignment(int index)
    {
        Fields.UpdateLayout();
        var row = index < 0 ? null : Assignments.ContainerFromIndex(index);
        var target = row?.FindDescendantOfType<Button>() ?? AddPhotosAction;
        target.Focus(NavigationMethod.Tab);
        target.BringIntoView();
        Fields.UpdateLayout();
    }

    private void RevealAssignment(object? sender, FocusChangedEventArgs e)
    {
        if (e.NavigationMethod == NavigationMethod.Tab && sender is Border row && row.Bounds.Height <= Fields.Viewport.Height)
            row.BringIntoView();
    }

    protected override void OnClosed(EventArgs e)
    {
        Assignments.ItemsSource = null;
        foreach (var photo in _photos)
            photo.Picture.Dispose();
        base.OnClosed(e);
    }
}
