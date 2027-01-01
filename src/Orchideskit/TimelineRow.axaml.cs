using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Orchideskit;

public partial class TimelineRow : UserControl
{
    public TimelineRow() => InitializeComponent();

    internal TimelineRow(HistoryEntry entry, bool matching, EventPicture[] photos) : this()
    {
        var target = $"{entry.Kind}, {entry.DateText}";
        if (matching)
        {
            EventNumber.Text = $"Event #{entry.EventId}";
            EventNumber.IsVisible = true;
            target += $", {EventNumber.Text}";
        }
        AutomationProperties.SetName(EditAction, $"Edit {target}");
        AutomationProperties.SetName(AddChildAction, $"Add child, {target}");
        AutomationProperties.SetName(AddPhotosAction, $"Add photos to {target}");
        AutomationProperties.SetName(EditCaptionsAction, $"Edit captions for {target}");
        AutomationProperties.SetName(ManagePhotosAction, $"Manage photos for {target}");
        Pictures.IsVisible = photos.Length > 0;
        PhotoCount.Text = photos.Length == 1 ? "1 photo" : $"{photos.Length} photos";
        AutomationProperties.SetName(CountAction, $"View {PhotoCount.Text}, {target}");
        for (var index = 0; index < photos.Length; index++)
        {
            var picture = photos[index];
            var action = new Button
            {
                Classes = { "preview", "timelineAction", "eventPhoto" },
                TabIndex = 6,
                Content = picture
            };
            AutomationProperties.SetName(action, $"View photo {index + 1} of {photos.Length}, {target}");
            AutomationProperties.SetHelpText(action, $"{entry.Note} {picture.Caption}".Trim());
            Pictures.Children.Add(action);
        }
        GotFocus += TrackAction;
    }

    internal Button DiaryOpener(EventPhoto? original)
    {
        foreach (var action in Pictures.Children.OfType<Button>())
        {
            if (original is not null && action.Content is EventPicture picture &&
                picture.Photo.Id == original.Id && picture.Photo.Key == original.Key)
                return action;
        }
        return Pictures.IsVisible ? CountAction : AddPhotosAction;
    }

    private void TrackAction(object? sender, FocusChangedEventArgs e)
    {
        if (e.Source is not Button action ||
            this.FindAncestorOfType<ScrollViewer>() is not { Content: Control body } viewer)
            return;

        // A row can move when earlier content wraps. Compare positions in the scroll
        // content after arrange so scrolling alone never pulls the reader back.
        (Size Viewport, Point? Origin) Placement() => (viewer.Viewport, action.TranslatePoint(default, body));
        var previous = Placement();
        action.EffectiveViewportChanged += Reflow;
        action.LostFocus += StopTracking;

        void Reflow(object? source, EffectiveViewportChangedEventArgs args)
        {
            var current = Placement();
            if (current == previous)
                return;

            previous = current;
            if (current.Origin is not { } origin || current.Viewport.Height <= 0)
                return;

            var offset = viewer.Offset;
            var bottom = origin.Y + action.Bounds.Height;
            if (origin.Y < offset.Y)
                viewer.Offset = new Vector(offset.X, origin.Y);
            else if (bottom > offset.Y + current.Viewport.Height)
                viewer.Offset = new Vector(offset.X, bottom - current.Viewport.Height);
        }

        void StopTracking(object? source, FocusChangedEventArgs args)
        {
            action.EffectiveViewportChanged -= Reflow;
            action.LostFocus -= StopTracking;
        }
    }

    private void RevealEntry(object? sender, FocusChangedEventArgs e)
    {
        if (e.NavigationMethod == NavigationMethod.Tab && this.FindAncestorOfType<ScrollViewer>() is { } viewer &&
            Bounds.Height <= viewer.Viewport.Height)
            this.BringIntoView();
    }

    public static FuncValueConverter<string, bool> IsDivision { get; } = new(kind => kind == "Division");

    public static FuncValueConverter<string, Geometry> EventIcon { get; } = new(kind =>
        StreamGeometry.Parse(kind switch
        {
            "Bloom" => "M7 6a3 3 0 1 1 6 0 3.2 3.2 0 1 1 2 6 3.1 3.1 0 1 1-5 3 3.1 3.1 0 1 1-5-3 3.2 3.2 0 1 1 2-6Z M8 10a2 2 0 1 0 4 0a2 2 0 1 0-4 0",
            "Repotting" => "M10 11V9Q3 9 3 3Q10 3 10 9Q10 3 17 2Q17 9 10 9 M4 11H16L14 18H6Z",
            "Fertilizing" => "M10 2Q4 10 4 12A6 6 0 0 0 16 12Q16 10 10 2Z M7 12Q7 15 10 15",
            "Division" => "M10 18V10M10 10L4 4M10 10L16 4M4 9V4H9M11 4H16V9",
            "General note" => "M4 2H16V18H4Z M7 6H13 M7 10H13 M7 14H10",
            "Pest control" => "M10 2Q13 4 17 5V9Q17 15 10 18Q3 15 3 9V5Q7 4 10 2Z M7 10L9 12 13 8",
            "Restored" => "M7 3L2 8L7 13 M2 8H12A5 5 0 0 1 12 18H10",
            _ => "M2 3H18V7H2Z M4 7V17H16V7 M8 10H12"
        }));
}
