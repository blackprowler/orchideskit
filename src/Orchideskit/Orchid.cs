using System.Globalization;

namespace Orchideskit;

public sealed record Orchid(long Id, string Name, string Notes = "", string Seller = "", long? PurchasePriceCents = null)
{
    public string? PurchasePriceText => (PurchasePriceCents / 100m)?.ToString("F2", CultureInfo.InvariantCulture);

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
