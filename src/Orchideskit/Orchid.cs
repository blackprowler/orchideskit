namespace Orchideskit;

public sealed record Orchid(long Id, string Name, string Notes = "", string Seller = "")
{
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
