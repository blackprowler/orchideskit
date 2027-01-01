using System.Data.Common;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media.Imaging;

namespace Orchideskit;

public partial class ProfilePhotoWindow : Window
{
    private readonly PhotoDraftRow[] _drafts = [];
    private readonly PhotoTarget? _editing;
    private PhotoFramingEditor? _framing;
    private Task _openingOriginal = Task.CompletedTask;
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

    internal ProfilePhotoWindow(Orchid plant, ProfilePhotoRow row)
        : this(plant, new PhotoDraftRow(row), new PhotoTarget(plant.Id, null, row.Photo.Id, row.Photo.Frame))
    {
        // The date hint disappears on Crop and rotate. Keep both tabs above it.
        Grid.SetRow(EditTabs, 2);
        Grid.SetRow(DateHint, 3);
    }

    internal ProfilePhotoWindow(Orchid plant, HistoryEntry entry, EventPicture picture)
        : this(plant, new PhotoDraftRow(picture), new PhotoTarget(plant.Id, entry.EventId, picture.Photo.Id, picture.Photo.Frame))
    {
        _eventId = ShowEvent(entry);
    }

    private ProfilePhotoWindow(Orchid plant, PhotoDraftRow draft, PhotoTarget target) : this(plant)
    {
        _editing = target;
        _drafts = [draft];
        var album = target.EventId.HasValue ? "Event photos" : "Profile photos";
        AlbumTitle.Text = $"{album} · Photo #{target.Id}";
        // Keep the number beside the draft, but announce it once in the fixed heading.
        AutomationProperties.SetAccessibilityView(draft.FileName, AccessibilityView.Raw);
        EditTabs.IsVisible = true;
        PhotoActions.MarkChoice(DetailsTab, true);
        PhotoActions.MarkChoice(CropTab, false);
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
        if (_editing is null)
            AlbumTitle.Text = "Event photos";
        DateHint.Text = $"{target.Kind} · {target.DateText} · Event #{id}";
        return id;
    }

    internal async Task<bool> ShowReview(Window owner)
    {
        RequestedThemeVariant = owner.RequestedThemeVariant;
        FitReview(_forDraft && owner.Owner is Window workspace ? workspace : owner);

        try
        {
            foreach (var draft in _drafts)
                draft.ShowPreview();
            return await ShowDialog<bool>(owner);
        }
        finally
        {
            // The owner holds the collection lease and stays disabled until even a
            // cancelled dialog's background read has released its files and pixels.
            await _openingOriginal;
            _framing?.Release();
            foreach (var draft in _drafts)
                draft.ReleasePreview();
        }
    }

    private void FitReview(Window owner)
    {
        var batch = _drafts.Length > 1;
        var width = Math.Min(batch || _editing is not null ? 928 : 760, owner.ClientSize.Width - 16);
        var singleHeight = _editing is null ? 480 : 640;
        var height = Math.Min(batch ? 760 : singleHeight, owner.ClientSize.Height - 32);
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
        Pages.SizeChanged += (_, e) =>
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

    private void ShowDetails(object? sender, RoutedEventArgs e) => SelectPage(crop: false);

    private async void ShowCrop(object? sender, RoutedEventArgs e)
    {
        if (_editing is not { } target || !Editor.IsEnabled)
            return;

        if (_framing is null)
        {
            _framing = new PhotoFramingEditor();
            _framing.Retry.Click += ShowCrop;
            Pages.Children.Add(_framing);
        }
        SelectPage(crop: true);
        if (_framing.Ready || !_openingOriginal.IsCompleted)
            return;

        if (sender == _framing.Retry)
            CropTab.Focus(NavigationMethod.Tab);
        SaveAction.IsEnabled = false;
        _openingOriginal = _framing.OpenAsync(Store, target);
        await _openingOriginal;
        if (IsVisible)
            SaveAction.IsEnabled = _framing.Ready || ReviewArea.IsVisible;
    }

    private void SelectPage(bool crop)
    {
        if (_editing is null || _framing is null)
            return;

        PhotoActions.MarkChoice(DetailsTab, !crop);
        PhotoActions.MarkChoice(CropTab, crop);
        ReviewArea.IsVisible = !crop;
        _framing.IsVisible = crop;
        DateHint.IsVisible = !crop || _eventId.HasValue;
        SaveAction.IsEnabled = _openingOriginal.IsCompleted && (!crop || _framing.Ready);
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

    private bool ValidateDraft(PhotoDraftRow[] included)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (included.FirstOrDefault(row => !Orchid.IsValidEventDate(row.Date, today)) is { } invalid)
        {
            SelectPage(crop: false);
            Message.Text = "Enter a valid date no later than today or leave it blank.";
            UpdateLayout();
            invalid.DateInput.Focus(NavigationMethod.Tab);
            return false;
        }
        if (_framing?.InvalidTrim is { } field)
        {
            SelectPage(crop: true);
            Message.Text = "Enter a whole number of pixels, starting at zero.";
            UpdateLayout();
            field.Focus(NavigationMethod.Tab);
            return false;
        }
        return true;
    }

    private async void Save(object? sender, RoutedEventArgs e)
    {
        if (!SaveAction.IsEffectivelyEnabled || !IsVisible)
            return;

        var included = _drafts.Where(row => row.Included).ToArray();
        if (!ValidateDraft(included))
            return;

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
        catch (OversizedOriginalException error)
        {
            Message.Text = error.Message;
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
        if (_editing is { } target)
        {
            var date = included[0].Date;
            var caption = included[0].Caption;
            var changes = _framing?.Changes;
            return Task.Run(() => store.SavePhotoEdit(target, date, caption, changes));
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
