namespace Orchideskit;

public sealed record Orchid(long Id, string Name)
{
    public bool MatchesName(string fragment) => Name.Contains(fragment, StringComparison.OrdinalIgnoreCase);

    public static string NormalizeName(string? name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return name.Trim();
    }
}
