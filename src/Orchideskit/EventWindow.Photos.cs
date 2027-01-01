using System.Collections.ObjectModel;
using System.Data.Common;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;

namespace Orchideskit;

internal sealed record DraftPhoto(Orchid Plant, int Number, PhotoImport File, Bitmap Picture)
{
    // Keep the full name in the scrolling draft and the fixed feedback short enough
    // to leave room for the removal action at the minimum window size.
    private string FileName => Path.GetFileName(File.Path).ReplaceLineEndings(" ");
    private bool UseNumber => FileName.Length > 32 || FileName.Any(char.IsControl);
    public string Name => UseNumber ? $"Photo {Number} · {FileName}" : FileName;
    public string RemoveLabel => $"Remove from draft, photo {Number}, {FileName}, {Plant.Name} #{Plant.Id}";
    internal string FeedbackName => UseNumber ? $"Photo {Number}" : $"“{FileName}”";
}

public partial class EventWindow
{
    private readonly Dictionary<long, ObservableCollection<DraftPhoto>> _photos = [];
    private readonly HashSet<DraftPhoto> _changed = [];
    private int _nextPhoto;

    internal Func<FilePickerOpenOptions, Task<string[]>>? PickPhotoPaths { get; init; }

    public static FuncValueConverter<int, string> PhotoQuantity { get; } = new(count => count switch
    {
        0 => "No photos",
        1 => "1 photo",
        _ => $"{count} photos"
    });

    private ScrollViewer PhotoScroll => _recipients is null ? Fields : RecipientScroll;

    private void SetRecipientPhotos(object? sender, EventArgs e)
    {
        if (sender is ItemsControl list)
            list.ItemsSource = list.DataContext is Orchid plant ? _photos.GetValueOrDefault(plant.Id) : null;
    }

    private PhotoImport[] PhotosForSave(long id) => _photos[id].Select(photo => photo.File).ToArray();

    private async void AddPhotos(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { IsEffectivelyEnabled: true, IsEffectivelyVisible: true, DataContext: Orchid plant } action)
            return;

        var photos = _photos[plant.Id];
        var position = PhotoScroll.Offset;
        var feedback = Message.Text;
        Entry.IsEnabled = false;
        try
        {
            Message.Text = "Choosing photos…";
            var paths = await PhotoPicker.Choose(this, PickPhotoPaths, "Add event photos");
            if (paths.Length == 0)
                return;

            Message.Text = "Checking photos…";
            var pending = photos.Select(photo => photo.File.Digest!).ToArray();
            var selection = await Task.Run(() => Store.ReviewEventPhotos(plant.Id, paths, pending));
            var review = new ProfilePhotoWindow(plant, selection, forDraft: true) { Store = Store };
            if (!await review.ShowReview(this))
                return;

            foreach (var (file, picture) in review.Accepted)
                photos.Add(new DraftPhoto(plant, ++_nextPhoto, file, picture));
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
            PhotoScroll.UpdateLayout();
            PhotoScroll.Offset = position;
            action.Focus(NavigationMethod.Tab);
            action.BringIntoView();
            PhotoScroll.UpdateLayout();
        }
    }

    private void RequireNewSelection(PhotoChangedException error)
    {
        // The same reviewed original may have been accepted for several recipients.
        _changed.UnionWith(_photos.Values.SelectMany(photos => photos).Where(photo =>
            photo.File.Digest == error.ReviewedDigest && CollectionFiles.SamePath(Path.GetFullPath(photo.File.Path), error.SourcePath)));
        SaveAction.IsEnabled = _changed.Count == 0;
        Message.Text = ChangedFileMessage("A photo");
    }

    private string? ChangedFileMessage(string? fallback = null)
    {
        var photo = _changed.FirstOrDefault();
        var name = photo?.FeedbackName ?? fallback;
        if (photo is not null && _recipients is not null)
            name += $" for orchid #{photo.Plant.Id}";
        return name is null ? null : $"{name} changed after review. Remove it from the draft and choose it again.";
    }

    private void DiscardRecipientPhotos(long orchidId)
    {
        var photos = _photos[orchidId];
        _photos.Remove(orchidId);
        foreach (var photo in photos)
            photo.Picture.Dispose();
        if (_changed.Count > 0)
        {
            _changed.ExceptWith(photos);
            Message.Text = ChangedFileMessage();
        }
    }

    private void RemoveDraftPhoto(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { IsEffectivelyEnabled: true, DataContext: DraftPhoto photo })
            return;

        var photos = _photos[photo.Plant.Id];
        var index = photos.IndexOf(photo);
        if (index < 0)
            return;
        photos.RemoveAt(index);
        photo.Picture.Dispose();
        _changed.Remove(photo);
        SaveAction.IsEnabled = _changed.Count == 0;
        Message.Text = ChangedFileMessage();
        FocusAssignment(photo.Plant, Math.Min(index, photos.Count - 1));
    }

    private void FocusAssignment(Orchid plant, int index)
    {
        PhotoScroll.UpdateLayout();
        var recipient = Recipients.ContainerFromItem(plant);
        var list = recipient?.FindDescendantOfType<ItemsControl>() ?? Assignments;
        var row = index < 0 ? null : list.ContainerFromIndex(index);
        var target = row?.FindDescendantOfType<Button>() ??
            recipient?.GetVisualDescendants().OfType<Button>().FirstOrDefault(button => button.Classes.Contains("addPhotos")) ??
            AddPhotosAction;
        target.Focus(NavigationMethod.Tab);
        target.BringIntoView();
        PhotoScroll.UpdateLayout();
    }

    private void RevealAssignment(object? sender, FocusChangedEventArgs e)
    {
        if (e.NavigationMethod != NavigationMethod.Tab || sender is not Control row)
            return;

        // Remove sits in the recipient header. Keep the photos with it when the whole row fits.
        var height = PhotoScroll.Viewport.Height;
        if (row.DataContext is Orchid plant && Recipients.ContainerFromItem(plant) is { } recipient &&
            recipient.Bounds.Height <= height)
            recipient.BringIntoView();
        else if (row.Bounds.Height <= height)
            row.BringIntoView();
        else if (e.Source is Control action)
            action.BringIntoView();
    }

    protected override void OnClosed(EventArgs e)
    {
        Assignments.ItemsSource = null;
        Recipients.ItemsSource = null;
        foreach (var photo in _photos.Values.SelectMany(photos => photos))
            photo.Picture.Dispose();
        base.OnClosed(e);
    }
}
