using System.Data.Common;
using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;

namespace Orchideskit;

internal sealed partial class PhotoFramingEditor : UserControl
{
    private readonly TextBox[] _fields;
    private PhotoSelection? _opening;
    private PhotoSelection? _selection;
    private bool _updating;

    internal PhotoSelection? Changes => _selection == _opening ? null : _selection;
    internal bool Ready => _selection is not null;
    internal TextBox? InvalidTrim => Ready ? _fields.FirstOrDefault(input => !ReadPixels(input, out _)) : null;

    public PhotoFramingEditor()
    {
        InitializeComponent();
        _fields = [LeftInput, TopInput, RightInput, BottomInput];
        Scroller.SizeChanged += (_, e) => LayoutTrims(e.NewSize);
        Surface.Changed += ShowSelection;
        BindEdge(LeftInput, TrimEdge.Left);
        BindEdge(TopInput, TrimEdge.Top);
        BindEdge(RightInput, TrimEdge.Right);
        BindEdge(BottomInput, TrimEdge.Bottom);
        RotateLeft.Click += (_, _) => ShowSelection(_selection!.Rotate(right: false));
        RotateRight.Click += (_, _) => ShowSelection(_selection!.Rotate(right: true));
        Reset.Click += (_, _) => ShowSelection(_selection!.Reset());
    }

    private void LayoutTrims(Size viewport)
    {
        var beside = viewport.Width >= Math.Max(720, 36 * FontSize);
        Grid.SetRow(Settings, beside ? 0 : 1);
        Grid.SetColumn(Settings, beside ? 1 : 0);
        Settings.Margin = beside ? new Thickness(18, 0, 0, 0) : new Thickness(0, 8, 0, 0);
        Settings.Width = beside ? Math.Max(240, 13 * FontSize) : double.NaN;
        Insets.Columns = beside || viewport.Width < 22 * FontSize ? 2 : 4;
        Body.MinHeight = Math.Max(0, viewport.Height - Body.Margin.Top - Body.Margin.Bottom);
    }

    internal async Task OpenAsync(OrchidStore store, PhotoTarget target)
    {
        Status.Text = "Opening original…";
        Retry.IsVisible = false;
        try
        {
            var (picture, selection) = await Task.Run(() => OpenPicture(store, target));
            if (TopLevel.GetTopLevel(this) is not Window { IsVisible: true })
            {
                picture.Dispose();
                return;
            }
            Surface.SetPhoto(picture, target.Id);
            _opening = selection;
            ShowSelection(selection);
            Opening.IsVisible = false;
            Scroller.IsVisible = true;
        }
        catch (Exception error) when (error is DbException or IOException or UnauthorizedAccessException or
            NotSupportedException or ArgumentException or InvalidOperationException)
        {
            Status.Text = FileLinkException.Guidance(error) is { } guidance
                ? $"Couldn’t open the original. {guidance}"
                : "Couldn’t open the original. Check or restore the stored photo, then retry. You can still edit Details.";
            Retry.IsVisible = true;
        }
    }

    private static (Bitmap Picture, PhotoSelection Selection) OpenPicture(OrchidStore store, PhotoTarget target)
    {
        using var image = PhotoImage.ForEditing(store.EditingOriginal(target), target.Frame, out var selection);
        return (ProfileAlbum.CopyPixels(image), selection);
    }

    internal void Release() => Surface.Release();

    private void BindEdge(TextBox field, TrimEdge edge)
    {
        AutomationProperties.SetHelpText(field, "Use Up or Down to adjust by one pixel.");
        field.TextChanging += (_, _) => EditEdge(field, edge);
        field.LostFocus += (_, _) =>
        {
            if (ReadPixels(field, out _))
                NormalizeEdge(field, edge);
        };
        field.AddHandler(KeyDownEvent, (_, e) => StepEdge(field, edge, e), RoutingStrategies.Tunnel);
    }

    private static bool ReadPixels(TextBox field, out int value) =>
        int.TryParse(field.Text, NumberStyles.None, CultureInfo.InvariantCulture, out value);

    private void EditEdge(TextBox field, TrimEdge edge)
    {
        if (_updating || _selection is not { } selection)
            return;

        if (ReadPixels(field, out var value))
            Display(selection.SetEdge(edge, value));
        Surface.IsEnabled = RotateLeft.IsEnabled = RotateRight.IsEnabled = InvalidTrim is null;
    }

    private void NormalizeEdge(TextBox field, TrimEdge edge)
    {
        if (_selection is { } selection)
            field.Text = EdgeValue(selection.Trim, edge).ToString(CultureInfo.InvariantCulture);
    }

    private void StepEdge(TextBox field, TrimEdge edge, KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.None || e.Key is not (Key.Up or Key.Down) ||
            _selection is not { } selection)
            return;

        var value = EdgeValue(selection.Trim, edge) + (e.Key == Key.Up ? 1 : -1);
        Display(selection.SetEdge(edge, value));
        NormalizeEdge(field, edge);
        field.SelectAll();
        e.Handled = true;
    }

    private static int EdgeValue(PhotoTrim trim, TrimEdge edge) => edge switch
    {
        TrimEdge.Left => trim.Left,
        TrimEdge.Top => trim.Top,
        TrimEdge.Right => trim.Right,
        TrimEdge.Bottom => trim.Bottom,
        _ => throw new ArgumentOutOfRangeException(nameof(edge))
    };

    private void ShowSelection(PhotoSelection selection)
    {
        Display(selection);
        _updating = true;
        NormalizeEdge(LeftInput, TrimEdge.Left);
        NormalizeEdge(TopInput, TrimEdge.Top);
        NormalizeEdge(RightInput, TrimEdge.Right);
        NormalizeEdge(BottomInput, TrimEdge.Bottom);
        _updating = false;
        Surface.IsEnabled = RotateLeft.IsEnabled = RotateRight.IsEnabled = true;
    }

    private void Display(PhotoSelection selection)
    {
        _selection = selection;
        Surface.Show(selection);
        var width = selection.Width - selection.Trim.Left - selection.Trim.Right;
        var height = selection.Height - selection.Trim.Top - selection.Trim.Bottom;
        Dimensions.Text = $"{width} × {height} pixels · {selection.Turns * 90}°";
    }
}
