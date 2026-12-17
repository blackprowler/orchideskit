using System.Globalization;

namespace Orchideskit;

// These values are stored in the collection database.
public enum Classification
{
    Unspecified = 0,
    Species = 1,
    Hybrid = 2
}

public sealed record Orchid(long Id, string Name, string Notes = "", string Seller = "",
    long? PurchasePriceCents = null, string? AcquisitionDate = null,
    Classification Classification = Classification.Unspecified)
{
    public string? PurchasePriceText => (PurchasePriceCents / 100m)?.ToString("F2", CultureInfo.InvariantCulture);

    public string? AcquisitionDateText => AcquisitionDate is { Length: > 4 } date && TryReadAcquisitionDate(date, out var firstDay)
        ? firstDay.ToString(date.Length == 7 ? "MMMM yyyy" : "d MMMM yyyy", CultureInfo.InvariantCulture)
        : AcquisitionDate;

    public static bool IsValidAcquisitionDate(string? date, DateOnly today) =>
        date is null || (TryReadAcquisitionDate(date, out var firstDay) && firstDay <= today);

    private static bool TryReadAcquisitionDate(string date, out DateOnly firstDay)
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
        var point = text.IndexOf('.');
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
