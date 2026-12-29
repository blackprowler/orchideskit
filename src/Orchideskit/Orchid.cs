using System.Globalization;

namespace Orchideskit;

// These values are stored in the collection database.
public enum Classification
{
    Unspecified = 0,
    Species = 1,
    Hybrid = 2
}

public sealed record HistoryEntry(long? EventId, string Kind, string? Date, string Note, string Fertilizer = "")
{
    public static IReadOnlyList<string> Kinds { get; } =
        ["Bloom", "Repotting", "Division", "General note", "Fertilizing", "Pest control"];

    public string DateText => Orchid.FormatDate(Date) ?? "Date unknown";
    public string Description => string.Join(", ", new[] { Kind, DateText, Fertilizer, Note }.Where(s => s.Length > 0));

    public bool HasChildren(IEnumerable<Orchid> plants) =>
        EventId is long id && plants.Any(p => p.Origin?.EventId == id);

    public bool IsValid(DateOnly today) => Kinds.Contains(Kind) && (Kind == "Fertilizing" || Fertilizer == "")
        && Orchid.IsValidEventDate(Date, today);
}

internal sealed record ActivityEntry(long OrchidId, string Name, HistoryEntry Event)
{
    public DateTime? RecordedUtc { get; init; }
    public string? SessionId { get; init; }
    public DateTime? RemovedUtc { get; init; }
    public string Label => $"{Name} #{OrchidId}";
}

internal sealed record ActivitySession(IReadOnlyList<ActivityEntry> Entries);

// A null replacement keeps each original value. Only an explicit clear supplies an empty string.
internal sealed record ActivityChanges(string? Date, string? Note, string? Fertilizer)
{
    internal ActivityEntry Apply(ActivityEntry target) => target with
    {
        Event = target.Event with
        {
            Date = Date == "" ? null : Date ?? target.Event.Date,
            Note = Note ?? target.Event.Note,
            Fertilizer = Fertilizer ?? target.Event.Fertilizer
        }
    };
}

public sealed record ArchiveEntry(string Reason, string? Date, string Note)
{
    public static IReadOnlyList<string> Reasons { get; } = ["Died", "Sold", "Given away", "Other"];
}

public sealed record DivisionOrigin(long EventId, long MotherId, string? Date);

public sealed record Orchid(long Id, string Name, string Notes = "", string Seller = "",
    long? PurchasePriceCents = null, string? AcquisitionDate = null,
    Classification Classification = Classification.Unspecified, ArchiveEntry? Archive = null,
    DivisionOrigin? Origin = null)
{
    public string? PurchasePriceText => (PurchasePriceCents / 100m)?.ToString("F2", CultureInfo.InvariantCulture);

    public string? AcquisitionDateText => FormatDate(AcquisitionDate);

    public static string? FormatDate(string? date)
    {
        if (date is not { Length: > 4 } || !TryReadDate(date, out var firstDay))
            return date;
        var format = date.Length == 7 ? "MMMM yyyy" : "d MMMM yyyy";
        return firstDay.ToString(format, CultureInfo.InvariantCulture);
    }

    public static bool IsValidAcquisitionDate(string? date, DateOnly today) => IsValidEventDate(date, today);

    public static bool IsValidEventDate(string? date, DateOnly today) =>
        date is null || (TryReadDate(date, out var firstDay) && firstDay <= today);

    internal static bool TryReadDate(string date, out DateOnly firstDay)
    {
        // Compare partial dates by the start of the period, but never store a guessed day.
        var fullDate = date.Length switch
        {
            4 => date + "-01-01",
            7 => date + "-01",
            10 => date,
            _ => null
        };
        return DateOnly.TryParseExact(fullDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out firstDay);
    }

    public static bool TryParsePurchasePrice(string? draft, out long? cents)
    {
        cents = null;
        if (string.IsNullOrWhiteSpace(draft))
            return true;

        var text = draft.Trim().Replace(',', '.');
        var point = text.IndexOf('.', StringComparison.Ordinal);
        if (point >= 0 && text.Length - point - 1 > 2)
            return false;

        if (!decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var euros)
            || euros > long.MaxValue / 100m)
            return false;

        cents = (long)(euros * 100m);
        return true;
    }

    public bool MatchesName(string fragment) => Name.Contains(fragment, StringComparison.OrdinalIgnoreCase);

    public static string[] SellerNames(IEnumerable<Orchid> plants) => plants
        .Select(plant => plant.Seller)
        .Where(seller => seller.Length > 0)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .Order(StringComparer.OrdinalIgnoreCase)
        .ToArray();

    public static string NormalizeName(string? name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return name.Trim();
    }
}
