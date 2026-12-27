using Xunit;

namespace Orchideskit.Tests.Specs.Domain;

public sealed class OrchidDomainSpecs
{
    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("   \t  ", null)]
    [InlineData("0", 0L)]
    [InlineData("0.00", 0L)]
    [InlineData("0,00", 0L)]
    [InlineData("12", 1200L)]
    [InlineData("12.5", 1250L)]
    [InlineData("12,50", 1250L)]
    [InlineData("  19.99  ", 1999L)]
    [InlineData("123456.78", 12345678L)]
    public void TryParsePurchasePriceAcceptsBlankZeroAndValidAmounts(string? draft, long? expectedCents)
    {
        Assert.True(Orchid.TryParsePurchasePrice(draft, out var cents));
        Assert.Equal(expectedCents, cents);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("-0.01")]
    [InlineData("+5")]
    [InlineData("12.345")]
    [InlineData("12,345")]
    [InlineData("€12.50")]
    [InlineData("12.5.0")]
    [InlineData("1,000.50")]
    [InlineData("free")]
    [InlineData("999999999999999999")]
    public void TryParsePurchasePriceRejectsNegativeMalformedAndOverflowValues(string draft)
    {
        Assert.False(Orchid.TryParsePurchasePrice(draft, out var cents));
        Assert.Null(cents);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(0L, "0.00")]
    [InlineData(5L, "0.05")]
    [InlineData(1250L, "12.50")]
    public void PurchasePriceTextFormatsInvariantDecimals(long? cents, string? expected)
    {
        var plant = new Orchid(1, "Vanda", PurchasePriceCents: cents);
        Assert.Equal(expected, plant.PurchasePriceText);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("2022", "2022")]
    [InlineData("2022-03", "March 2022")]
    [InlineData("2024-02-29", "29 February 2024")]
    [InlineData("2024-12-01", "1 December 2024")]
    [InlineData("not-a-date", "not-a-date")]
    public void FormatDatePreservesPrecisionAndReadableMonthNames(string? raw, string? expected)
    {
        Assert.Equal(expected, Orchid.FormatDate(raw));
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("2024", true)]
    [InlineData("2024-02", true)]
    [InlineData("2024-02-29", true)]
    [InlineData("2024-03", false)]
    [InlineData("2024-03-01", false)]
    [InlineData("2025", false)]
    [InlineData("2023-02-29", false)]
    [InlineData("2022-04-31", false)]
    [InlineData("2022-00", false)]
    [InlineData("2022-13", false)]
    [InlineData("2022-3", false)]
    [InlineData("0000", false)]
    [InlineData("02/29/2024", false)]
    [InlineData("", false)]
    public void EventAndAcquisitionDatesValidateFormatLeapYearsAndUpperBound(string? date, bool expectedValid)
    {
        var leapDay = new DateOnly(2024, 2, 29);
        Assert.Equal(expectedValid, Orchid.IsValidEventDate(date, leapDay));
        Assert.Equal(expectedValid, Orchid.IsValidAcquisitionDate(date, leapDay));
    }

    [Theory]
    [InlineData("  Phalaenopsis 'Léa'  ", "Phalaenopsis 'Léa'")]
    [InlineData("\tVanda\r\n", "Vanda")]
    public void NormalizeNameTrimsSurroundingWhitespace(string input, string expected)
    {
        Assert.Equal(expected, Orchid.NormalizeName(input));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\r\n")]
    public void NormalizeNameRejectsMissingOrWhitespaceOnlyNames(string? input)
    {
        Assert.ThrowsAny<ArgumentException>(() => Orchid.NormalizeName(input));
    }

    [Theory]
    [InlineData("Phalaenopsis 'Léa'", "", true)]
    [InlineData("Phalaenopsis 'Léa'", "léa", true)]
    [InlineData("Phalaenopsis 'Léa'", "LÉA", true)]
    [InlineData("Phalaenopsis 'Léa'", "vanda", false)]
    public void MatchesNameIsCaseInsensitiveAndSupportsAccentedCharacters(string name, string fragment, bool expected)
    {
        var plant = new Orchid(1, name);
        Assert.Equal(expected, plant.MatchesName(fragment));
    }

    [Fact]
    public void SellerNamesDeduplicatesCaseInsensitivelyExcludesBlanksAndSorts()
    {
        Orchid[] plants =
        [
            new(1, "A", Seller: "zeta Nursery"),
            new(2, "B", Seller: ""),
            new(3, "C", Seller: "Alpha Orchids"),
            new(4, "D", Seller: "alpha orchids"),
            new(5, "E", Seller: "Beta Blooms")
        ];

        var sellers = Orchid.SellerNames(plants);

        Assert.Equal(3, sellers.Length);
        Assert.Equal("Beta Blooms", sellers[1]);
        Assert.Equal("zeta Nursery", sellers[2]);
        Assert.Equal("Alpha Orchids", sellers[0], StringComparer.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("Bloom", "2024-02", "", true)]
    [InlineData("Repotting", null, "", true)]
    [InlineData("Division", "2024", "", true)]
    [InlineData("General note", "2024-02-29", "", true)]
    [InlineData("Fertilizing", "2024-02", "20-20-20", true)]
    [InlineData("Fertilizing", null, "", true)]
    [InlineData("Bloom", "2024-02", "20-20-20", false)]
    [InlineData("Restored", "2024-02", "", false)]
    [InlineData("Archived: Sold", "2024-02", "", false)]
    [InlineData("Bloom", "2025", "", false)]
    public void HistoryEntryValidationEnforcesKindFertilizerAndDateRules(string kind, string? date, string fertilizer, bool expected)
    {
        var entry = new HistoryEntry(null, kind, date, "Note", fertilizer);
        Assert.Equal(expected, entry.IsValid(new DateOnly(2024, 2, 29)));
    }

    [Fact]
    public void HistoryEntryFormatsDescriptionAndDetectsLinkedChildrenByEventId()
    {
        var unlinked = new HistoryEntry(null, "General note", null, "New root");
        Assert.Equal("Date unknown", unlinked.DateText);
        Assert.Equal("General note, Date unknown, New root", unlinked.Description);

        var division = new HistoryEntry(42, "Division", "2024-02", "Two offsets");
        var feeding = new HistoryEntry(43, "Fertilizing", "2024-03", "Half dose", "Orchid Grow");
        Assert.Equal("Fertilizing, March 2024, Orchid Grow, Half dose", feeding.Description);

        Orchid[] plants =
        [
            new(1, "Vanda"),
            new(2, "Vanda", Origin: new DivisionOrigin(42, 1, "2024-02"))
        ];
        Assert.True(division.HasChildren(plants));
        Assert.False(feeding.HasChildren(plants));
        Assert.False(unlinked.HasChildren(plants));
    }
}
