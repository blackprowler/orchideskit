namespace Orchideskit;

public sealed record Orchid(long Id, string Name)
{
    public static string NormalizeName(string? name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return name.Trim();
    }
}
