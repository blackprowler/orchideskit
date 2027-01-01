using System.Data.Common;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media.Imaging;

namespace Orchideskit;

public partial class ProfilePhotoWindow : Window
{
    private readonly PhotoDraftRow[] _drafts = [];
    private readonly ProfilePhoto? _editing;
    private readonly long _orchidId;
    private readonly long? _eventId;
    private readonly EventPicture[] _captions = [];
    private readonly bool _forDraft;
    private bool _requiresSelection;

    internal (PhotoImport File, Bitmap Picture)[] Accepted { get; private set; } = [];
    public required OrchidStore Store { get; init; }

    public ProfilePhotoWindow() => InitializeComponent();

    private ProfilePhotoWindow(Orchid plant) : this()
    {
        DataContext = plant;
        _orchidId = plant.Id;
    }

    internal ProfilePhotoWindow(Orchid plant, ProfilePhotoRow row) : this(plant)
    {
        _editing = row.Photo;
        _drafts = [new PhotoDraftRow(row)];
        Title = "Edit photo";
        SaveAction.Content = "Save changes";
        Rows.ItemsSource = _drafts;
    }

    internal ProfilePhotoWindow(Orchid plant, ReviewedPhoto[] selection, HistoryEntry? target = null,
        bool forDraft = false) : this(plant)
    {
        _forDraft = forDraft;
        if (target is not null)
            _eventId = ShowEvent(target);
        else if (forDraft)
        {
            AlbumTitle.Text = "Event photos";
            DateHint.Text = "Photos use the event date. Save the event to keep these photos.";
        }
        var eventPhotos = forDraft || target is not null;
        _drafts = selection.Select((source, i) => new PhotoDraftRow(source, i + 1, eventPhotos)).ToArray();
        foreach (var draft in _drafts)
            draft.AddAnyway.IsCheckedChanged += (_, _) => UpdateCount();
        UpdateCount();
        if (selection.All(photo => photo.Problem is not null))
            Message.Text = "No readable photos. Cancel and choose other JPEG, PNG or WebP files.";
        Rows.ItemsSource = _drafts;
    }

    internal ProfilePhotoWindow(Orchid plant, HistoryEntry target, EventPicture[] photos) : this(plant)
    {
        _eventId = ShowEvent(target);
        _captions = photos;
        _drafts = photos.Select(photo => new PhotoDraftRow(photo)).ToArray();
        Title = "Edit captions";
        SaveAction.Content = "Save changes";
        Rows.ItemsSource = _drafts;
    }

    private long ShowEvent(HistoryEntry target)
    {
        var id = target.EventId ?? throw new ArgumentException("Choose a saved event.", nameof(target));
        AlbumTitle.Text = "Event photos";
        DateHint.Text = $"{target.Kind} · {target.DateText} · Event #{id}";
        return id;
    }

    internal async Task<bool> ShowReview(Window owner)
    {
        RequestedThemeVariant = owner.RequestedThemeVariant;
        if (_editing is null)
            FitReview(_forDraft && owner.Owner is Window workspace ? workspace : owner);
        else
            Width = Math.Min(Width, owner.ClientSize.Width);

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

    private void FitReview(Window owner)
    {
        var batch = _drafts.Length > 1;
        var width = Math.Min(batch ? 928 : 760, owner.ClientSize.Width - 16);
        var height = Math.Min(batch ? 760 : 480, owner.ClientSize.Height - 32);
        if (owner.Screens.ScreenFromVisual(owner) is { } screen)
        {
            var bounds = new WindowPlacement(0, 0, width, height, false, null)
                .Fit(screen.WorkingArea, screen.Scaling, new Size(MinWidth, MinHeight));
            width = bounds.Width;
            height = bounds.Height;
        }
        Width = width;
        Height = height;

        Editor.Margin = new Thickness(20, 12);
        Editor.RowSpacing = 6;
        PlantTitle.HorizontalAlignment = HorizontalAlignment.Left;
        ReviewArea.SizeChanged += (_, e) =>
        {
            var sharedHeading = e.NewSize.Width >= 30 * FontSize;
            Grid.SetRow(AlbumTitle, sharedHeading ? 0 : 1);
            Grid.SetColumn(AlbumTitle, sharedHeading ? 1 : 0);
            AlbumTitle.Margin = sharedHeading ? new Thickness(12, 0, 0, 0) : new Thickness(0, 8, 0, 0);

            // Reserve the scrollbar even when it disappears as the rows reflow.
            var rowWidth = e.NewSize.Width - Rows.Margin.Left - Rows.Margin.Right - 16;
            foreach (var draft in _drafts)
                draft.LayoutReview(rowWidth, batch);
        };
    }

    private void StartReview(object? sender, RoutedEventArgs e)
    {
        var first = _drafts[0];
        if (first.Included)
            (first.DateField.IsVisible ? first.DateInput : first.CaptionInput).Focus(NavigationMethod.Tab);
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

        if (_forDraft)
        {
            // Transfer just the accepted previews. The editor owns them until removal or dismissal.
            Accepted = included.Select(row => (row.Import(), row.TakePreview())).ToArray();
            Close(true);
            return;
        }

        Editor.IsEnabled = false;
        Message.Text = "Saving…";
        var saved = false;
        try
        {
            saved = await SavePhotos(included);
            if (!saved)
                Message.Text = _eventId is null
                    ? "This photo is no longer available. Cancel and reopen the profile."
                    : "This event or picture has changed. Cancel and reopen the orchid to review History.";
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

        if (_eventId is long id && _captions.Length > 0)
        {
            var changes = _captions.Select((picture, i) =>
                (picture.Photo.Id, picture.Photo.Key, _drafts[i].Caption)).ToArray();
            return Task.Run(() => store.SaveEventCaptions(_orchidId, id, changes));
        }

        var files = included.Select(row => row.Import()).ToArray();
        return Task.Run(() => store.ImportSelection(_orchidId, _eventId, files, CancellationToken.None).Length > 0);
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (!Editor.IsEnabled || e.CloseReason == WindowCloseReason.OwnerWindowClosing)
            e.Cancel = true;
    }

    private void Cancel(object? sender, RoutedEventArgs e) => Close(false);
}
