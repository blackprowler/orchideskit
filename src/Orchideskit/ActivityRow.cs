using System.ComponentModel;
using System.Globalization;

namespace Orchideskit;

internal sealed class ActivityMember(ActivityRow row, ActivityEntry entry) : INotifyPropertyChanged
{
    public ActivityRow Row => row;
    public ActivityEntry Entry => entry;
    public HistoryEntry Event => entry.Event;
    public string Label => $"{entry.Name} #{entry.OrchidId}";
    public string CheckLabel => $"Select {Label}, {Event.Kind}, {Event.DateText}, {row.Recording}";
    public event PropertyChangedEventHandler? PropertyChanged;

    public bool IsChecked
    {
        get;
        internal set
        {
            if (field == value)
                return;
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsChecked)));
        }
    }
}

internal sealed class ActivityRow : INotifyPropertyChanged
{
    private readonly ActivitySession _session;

    public ActivityRow(ActivitySession session)
    {
        _session = session;
        Members = session.Entries.Select(entry => new ActivityMember(this, entry)).ToArray();
        IsOpen = !IsGroup;
        Recording = session.RecordedUtc is DateTime time
            ? "Recorded " + time.ToLocalTime().ToString("d MMMM yyyy, HH:mm", CultureInfo.InvariantCulture)
            : "Recording time unknown";
        var first = session.Entries[0];
        var kind = session.Entries.All(e => e.Event.Kind == first.Event.Kind) ? first.Event.Kind : "Multiple event types";
        Summary = IsGroup ? $"{kind} · {SelectionReview.Quantity(Members.Length)}"
            : $"{first.Name}, ID {first.OrchidId}, {first.Event.Description}";
    }

    public ActivityMember[] Members { get; }
    public string Recording { get; }
    public string Summary { get; }
    public bool IsGroup => Members.Length > 1;
    public bool IsOpen { get; private set; }
    public string Action => IsOpen ? "Hide entries" : "Show entries";
    public string Description => IsGroup ? $"{Action}, {Summary}, {Recording}" : $"{Summary}, {Recording}";
    public event PropertyChangedEventHandler? PropertyChanged;

    public ActivityMember? SelectedMember
    {
        get;
        internal set
        {
            if (field == value)
                return;
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedMember)));
        }
    }

    internal bool Matches(ActivitySession session) =>
        _session.RecordedUtc == session.RecordedUtc && _session.Entries.SequenceEqual(session.Entries);

    public string CheckLabel => $"Select all, {Summary}, {Recording}";
    public bool? IsChecked => CheckedCount > 0 && CheckedCount < Members.Length ? null : CheckedCount > 0;
    public int CheckedCount { get; private set; }

    internal int SetChecked(bool value, ActivityMember? member = null)
    {
        var before = CheckedCount;
        if (member is null)
        {
            foreach (var target in Members)
                target.IsChecked = value;
            CheckedCount = value ? Members.Length : 0;
        }
        else if (member.IsChecked != value)
        {
            member.IsChecked = value;
            CheckedCount += value ? 1 : -1;
        }
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsChecked)));
        return CheckedCount - before;
    }

    internal void Toggle()
    {
        IsOpen = !IsOpen;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }
}
