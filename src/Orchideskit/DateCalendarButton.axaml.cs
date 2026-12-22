using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace Orchideskit;

public partial class DateCalendarButton : Button
{
    public static readonly StyledProperty<string?> DateTextProperty =
        AvaloniaProperty.Register<DateCalendarButton, string?>(nameof(DateText));

    protected override Type StyleKeyOverride => typeof(Button);

    public DateCalendarButton()
    {
        InitializeComponent();
        if (OperatingSystem.IsWindows())
            Classes.Add("windowCalendar");
    }

    public string? DateText
    {
        get => GetValue(DateTextProperty);
        set => SetValue(DateTextProperty, value);
    }

    public string DateName
    {
        get => AutomationProperties.GetName(Days) ?? "";
        set
        {
            AutomationProperties.SetName(this, $"{value} calendar");
            AutomationProperties.SetName(Days, value);
        }
    }

    protected override void OpenFlyout()
    {
        // Windows UI Automation queries the active window, even when a popup has local focus.
        if (!Classes.Contains("windowCalendar") || TopLevel.GetTopLevel(this) is not Window editor)
        {
            base.OpenFlyout();
            return;
        }

        var frame = new Border
        {
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12),
            Child = CalendarPanel
        };
        frame.Bind(Border.BorderBrushProperty, frame.GetResourceObservable("ControlEdgeBrush"));
        var picker = new Window
        {
            Title = $"{DateName} calendar",
            WindowDecorations = WindowDecorations.None,
            ShowInTaskbar = false,
            CanResize = false,
            SizeToContent = SizeToContent.WidthAndHeight,
            Classes = { "dialog" },
            RequestedThemeVariant = editor.RequestedThemeVariant,
            Position = this.PointToScreen(default),
            Content = frame
        };
        picker.SizeChanged += (_, e) => PlaceCalendar(editor, picker, e.NewSize);
        picker.Loaded += OpenCalendar;
        // Windows can deactivate the picker before delivering the press to the editor.
        picker.Deactivated += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            if (picker.IsVisible && !picker.IsActive)
                picker.Close();
        }, DispatcherPriority.Background);
        picker.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                picker.Close();
            }
        };
        // Consume the dismissing press before it can reach Save or another editor action.
        editor.AddHandler(PointerPressedEvent, DismissOutside, RoutingStrategies.Tunnel);
        picker.Closed += (_, _) =>
        {
            editor.RemoveHandler(PointerPressedEvent, DismissOutside);
            frame.Child = null;
            Focus(NavigationMethod.Tab);
        };
        picker.Show(editor);

        void DismissOutside(object? sender, PointerPressedEventArgs e)
        {
            e.Handled = true;
            picker.Close();
        }
    }

    private void PlaceCalendar(Window editor, Window picker, Size size)
    {
        var above = this.PointToScreen(new Point(0, -4));
        var below = this.PointToScreen(new Point(Bounds.Width, Bounds.Height + 4));
        var pixels = PixelSize.FromSize(size, picker.RenderScaling);
        var x = below.X - pixels.Width;
        var y = below.Y;
        if (editor.Screens.ScreenFromVisual(this) is { WorkingArea: var area })
        {
            var spaceBelow = area.Bottom - below.Y;
            if (spaceBelow < pixels.Height && above.Y - area.Y > spaceBelow)
                y = above.Y - pixels.Height;
            x = Math.Clamp(x, area.X, Math.Max(area.X, area.Right - pixels.Width));
            y = Math.Clamp(y, area.Y, Math.Max(area.Y, area.Bottom - pixels.Height));
        }
        picker.Position = new PixelPoint(x, y);
    }

    private void OpenCalendar(object? sender, EventArgs e)
    {
        var today = DateTime.Today;
        var text = DateText?.Trim() ?? "";
        DateTime? start = Orchid.TryReadDate(text, out var firstDay) && firstDay <= DateOnly.FromDateTime(today)
            ? firstDay.ToDateTime(TimeOnly.MinValue) : null;
        Days.DisplayMode = CalendarMode.Month;
        Days.DisplayDateEnd = today;
        Days.SelectedDate = text.Length == 10 ? start : null;
        Days.DisplayDate = start ?? today;
        Days.Focus(NavigationMethod.Tab);
    }

    private void UseDate(object? sender, RoutedEventArgs e)
    {
        if (Days.SelectedDate is not { } day)
            return;

        SetCurrentValue(DateTextProperty, day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        DismissCalendar(sender, e);
    }

    private void DismissCalendar(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(Days) is Window picker && picker.Owner == TopLevel.GetTopLevel(this))
            picker.Close();
        else
            Flyout!.Hide();
    }
}
