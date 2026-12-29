using Xunit;

namespace Orchideskit.Tests.Specs.Domain;

public sealed class PestControlDomainSpecs
{
    [Fact]
    public void PestControlAcceptsUnknownAndPartialDatesButNeverFutureDatesOrFertilizer()
    {
        var today = new DateOnly(2024, 2, 29);
        var pest = new HistoryEntry(null, "Pest control", null, "");
        Assert.True(pest.IsValid(today));
        Assert.True((pest with { Date = "2024" }).IsValid(today));
        Assert.True((pest with { Date = "2024-02" }).IsValid(today));
        Assert.True((pest with { Date = "2024-02-29", Note = "Checked leaves" }).IsValid(today));
        Assert.False((pest with { Date = "2023-02-29" }).IsValid(today));
        Assert.False((pest with { Date = "2024-03" }).IsValid(today));
        Assert.False((pest with { Fertilizer = "Grow" }).IsValid(today));
        Assert.False((pest with { Kind = "Pest Control" }).IsValid(today));
    }
}
