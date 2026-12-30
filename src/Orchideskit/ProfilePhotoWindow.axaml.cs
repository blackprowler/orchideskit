using System.Data.Common;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Orchideskit;

public partial class ProfilePhotoWindow : Window
{
    private readonly PhotoDraftRow[] _drafts = [];
    private readonly ProfilePhoto? _editing;
    private readonly long _orchidId;
    private bool _requiresSelection;

    public required OrchidStore Store { get; init; }

    public ProfilePhotoWindow() => InitializeComponent();

    internal ProfilePhotoWindow(Orchid plant, ProfilePhotoRow? row, ReviewedPhoto[] selection) : this()
    {
        DataContext = plant;
        _orchidId = plant.Id;
        if (row is not null)
        {
            _editing = row.Photo;
            _drafts = [new PhotoDraftRow(row)];
            Title = "Edit photo";
            SaveAction.Content = "Save changes";
        }
        else
        {
            _drafts = selection.Select((source, i) => new PhotoDraftRow(source, i + 1)).ToArray();
            foreach (var draft in _drafts)
                draft.AddAnyway.IsCheckedChanged += (_, _) => UpdateCount();
            UpdateCount();
            if (selection.All(photo => photo.Problem is not null))
                Message.Text = "No readable photos. Cancel and choose other JPEG, PNG or WebP files.";
        }
        Rows.ItemsSource = _drafts;
    }

    internal async Task<bool> ShowReview(Window owner)
    {
        try
        {
            foreach (var draft in _drafts)
                draft.ShowPreview();
            return await ShowDialog<bool>(owner);
        }
        finally
        {
            foreach (var draft in _drafts)
                draft.ReleasePreview();
        }
    }

    private void StartReview(object? sender, RoutedEventArgs e)
    {
        var first = _drafts[0];
        if (first.Included)
            first.DateInput.Focus(NavigationMethod.Tab);
        else if (first.AddAnyway.IsVisible)
            first.AddAnyway.Focus(NavigationMethod.Tab);
        else
            ReviewArea.Focus(NavigationMethod.Tab);
    }

    private void UpdateCount()
    {
        var count = _drafts.Count(row => row.Included);
        SaveAction.Content = count switch
        {
            0 => "Add photos",
            1 => "Add 1 photo",
            _ => $"Add {count} photos"
        };
        SaveAction.IsEnabled = count > 0 && !_requiresSelection;
    }

    private async void Save(object? sender, RoutedEventArgs e)
    {
        if (!SaveAction.IsEffectivelyEnabled || !IsVisible)
            return;

        var included = _drafts.Where(row => row.Included).ToArray();
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (included.FirstOrDefault(row => !Orchid.IsValidEventDate(row.Date, today)) is { } invalid)
        {
            Message.Text = "Enter a valid date no later than today or leave it blank.";
            invalid.DateInput.Focus(NavigationMethod.Tab);
            return;
        }

        Editor.IsEnabled = false;
        Message.Text = "Saving…";
        var saved = false;
        try
        {
            saved = await SavePhotos(included);
            if (!saved)
                Message.Text = "This photo is no longer available. Cancel and reopen the profile.";
        }
        catch (PhotoChangedException error)
        {
            Message.Text = error.Message;
            _requiresSelection = true;
            SaveAction.IsEnabled = false;
        }
        catch (Exception error) when (error is DbException or IOException or UnauthorizedAccessException or
            NotSupportedException or ArgumentException or InvalidOperationException)
        {
            Message.Text = FileLinkException.Guidance(error) ??
                "Couldn’t save. Check the files, folder access and free space, then try again.";
        }

        Editor.IsEnabled = true;
        if (saved)
            Close(true);
        else if (!SaveAction.Focus(NavigationMethod.Tab))
            CancelAction.Focus(NavigationMethod.Tab);
    }

    private Task<bool> SavePhotos(PhotoDraftRow[] included)
    {
        var store = Store;
        if (_editing is { } original)
        {
            var photo = original with { Date = included[0].Date, Caption = included[0].Caption };
            return Task.Run(() => store.SaveProfilePhoto(_orchidId, photo));
        }

        var files = included.Select(row =>
        {
            var source = row.SourcePhoto!;
            return new PhotoImport(source.Path, row.Date, row.Caption, source.Digest);
        }).ToArray();
        return Task.Run(() => store.ImportSelection(_orchidId, null, files, CancellationToken.None).Length > 0);
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (!Editor.IsEnabled || e.CloseReason == WindowCloseReason.OwnerWindowClosing)
            e.Cancel = true;
    }

    private void Cancel(object? sender, RoutedEventArgs e) => Close(false);
}
