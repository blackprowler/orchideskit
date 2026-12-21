using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Orchideskit;

public partial class DateCalendarButton : Button
{
    public static readonly StyledProperty<string?> DateTextProperty =
        AvaloniaProperty.Register<DateCalendarButton, string?>(nameof(DateText));

    protected override Type StyleKeyOverride => typeof(Button);

    public DateCalendarButton() => InitializeComponent();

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

    private void DismissCalendar(object? sender, RoutedEventArgs e) => Flyout!.Hide();
}
