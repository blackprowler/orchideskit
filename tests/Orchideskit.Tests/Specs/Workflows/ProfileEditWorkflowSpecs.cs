using Avalonia;
using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.ProfileEditData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class ProfileEditWorkflowSpecs
{
    private static readonly string[] Sellers = ["Blue Orchid Garden", "Maria", "Orchids & More", "blue orchid garden"];

    [Theory]
    [InlineData(720, 600, true)]
    [InlineData(1280, 800, false)]
    public Task CancelOrEscapeDiscardsAllSixFieldsAndReturnsToTheSameDuplicate(int width, int height, bool keyboard) =>
        CollectionAppDriver.RunWithSetupAsync(path => SeedDuplicates(path), async app =>
        {
            var before = app.VisibleOrchids.ToArray();
            var target = before[^1];
            await app.EditProfileAsync(target, byKeyboard: keyboard);
            Assert.Equal(Original, app.ReadProfileDraft());
            app.FillProfile(Changed);
            app.AssertSavedRow(target);
            Assert.Equal(before, app.OpenStore().ListAll());

            await app.CancelProfileAsync(escape: keyboard);
            app.AssertSavedRow(target);
            Assert.Equal(before, app.VisibleOrchids);
            await app.ReopenAsync();
            Assert.Equal(before, app.VisibleOrchids);
            await app.EditProfileAsync(target);
            Assert.Equal(Original, app.ReadProfileDraft());
            await app.CancelProfileAsync(escape: false);
        }, new Size(width, height));

    [Fact]
    public Task SellerSearchOffersEachMatchOnceOutsideTheFilterAndEnterAcceptsOnlyTheSuggestion() =>
        CollectionAppDriver.RunWithSetupAsync(path =>
        {
            var store = new OrchidStore(path);
            foreach (var seller in Sellers)
                store.SaveSeller(store.Add("Cattleya").Id, seller);
            store.Add("Vanda");
        }, async app =>
        {
            app.Search("Vanda");
            var target = Assert.Single(app.VisibleOrchids);
            await app.EditProfileAsync(target);
            var matches = await app.PickFirstSellerAsync("oRch");
            Assert.Equal(2, matches.Length);
            Assert.Equal("Blue Orchid Garden", matches[0], ignoreCase: true);
            Assert.Equal("Orchids & More", matches[1]);
            Assert.Equal(matches[0], app.ReadProfileDraft().Seller);
            app.AssertSavedRow(target);
            Assert.Equal(target, app.OpenStore().List().Single(p => p.Id == target.Id));
            await app.SaveProfileAsync(byKeyboard: true);
            await app.ReopenAsync();
            Assert.Equal(target with { Seller = matches[0] }, app.VisibleOrchids.Single(p => p.Id == target.Id));
        });

    [Fact]
    public Task ZeroEurosSurvivesReopeningAndClearingEveryOptionalFieldRestoresUnknown() =>
        CollectionAppDriver.RunWithSetupAsync(path => SeedDuplicates(path), async app =>
        {
            var target = app.VisibleOrchids[^1];
            await app.EditProfileAsync(target);
            app.ChangeProfileField("price", "0");
            await app.SaveProfileAsync();
            await app.ReopenAsync();
            var free = target with { PurchasePriceCents = 0 };
            await app.SelectOrchidAsync(free.Id);
            app.AssertSavedRow(free);
            Assert.Contains("€0.00", app.VisibleProfileText);

            await app.EditProfileAsync(free);
            Assert.Equal(Original with { Price = "0.00" }, app.ReadProfileDraft());
            var blank = new ProfileDraft(free.Name, Classification.Unspecified, "", "", "", "");
            app.FillProfile(blank);
            await app.SaveProfileAsync();
            await app.ReopenAsync();
            var cleared = new Orchid(target.Id, target.Name);
            await app.SelectOrchidAsync(cleared.Id);
            app.AssertSavedRow(cleared);
            Assert.Contains("No price recorded", app.VisibleProfileText);
            await app.EditProfileAsync(cleared);
            Assert.Equal(blank, app.ReadProfileDraft());
            await app.CancelProfileAsync(escape: true);
        });

    [Theory]
    [InlineData(null)]
    [InlineData("2023")]
    [InlineData("2023-02")]
    [InlineData("2023-02-14")]
    public Task EscapeFromCalendarKeepsTheOriginalPrecisionWhenSavingAnotherField(string? date) =>
        CollectionAppDriver.RunWithSetupAsync(path =>
        {
            var store = new OrchidStore(path);
            Assert.True(store.SaveAcquisitionDate(store.Add("Vanda").Id, date));
        }, async app =>
        {
            var plant = Assert.Single(app.VisibleOrchids);
            await app.EditProfileAsync(plant);
            app.ChangeProfileField("notes", "New bud");
            app.MoveAcquisitionDay(useDate: false);
            var draft = app.ReadProfileDraft();
            Assert.Equal(date ?? "", draft.Date);
            Assert.Equal("New bud", draft.Notes);
            await app.SaveProfileAsync();
            await app.ReopenAsync();
            Assert.Equal(plant with { AcquisitionDate = date, Notes = "New bud" }, Assert.Single(app.VisibleOrchids));
        });

    [Fact]
    public Task UseDateChangesOnlyTheDraftAndEnterInNotesAddsALineBeforeKeyboardSave() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var plant = Assert.Single(app.VisibleOrchids);
            await app.EditProfileAsync(plant, byKeyboard: true);
            app.ChangeProfileField("date", "2024-02-28");
            app.MoveAcquisitionDay(useDate: true);
            app.ChangeProfileField("notes", "Léa");
            app.AppendNoteLine("Second bloom!");
            var notes = $"Léa{Environment.NewLine}Second bloom!";
            Assert.Equal(notes, app.ReadProfileDraft().Notes);
            Assert.Equal("2024-02-29", app.ReadProfileDraft().Date);
            app.AssertSavedRow(plant);
            Assert.Equal(plant, Assert.Single(app.OpenStore().List()));
            await app.SaveProfileAsync(byKeyboard: true);
            await app.ReopenAsync();
            Assert.Equal(plant with { AcquisitionDate = "2024-02-29", Notes = notes }, Assert.Single(app.VisibleOrchids));
        }, "Vanda");

    [Theory]
    [InlineData("name", "   ", "name")]
    [InlineData("price", "-0.01", "positive")]
    [InlineData("price", "12,501", "decimal")]
    [InlineData("date", "2023-02-29", "valid")]
    [InlineData("date", "9999-12-31", "today")]
    public Task CorrectOnlyTheRejectedValueThenSaveTheIntactDraft(string field, string invalid, string feedback) =>
        CollectionAppDriver.RunWithSetupAsync(path => SeedDuplicates(path), async app =>
        {
            var before = app.VisibleOrchids.ToArray();
            var target = before[^1];
            await app.EditProfileAsync(target);
            app.FillProfile(Changed);
            app.ChangeProfileField(field, invalid);
            var rejected = app.ReadProfileDraft();
            await app.ExpectProfileErrorAsync(feedback);
            Assert.Equal(rejected, app.ReadProfileDraft());
            app.AssertSavedRow(target);
            Assert.Equal(before, app.OpenStore().ListAll());

            app.ChangeProfileField(field, field switch
            {
                "name" => Changed.Name,
                "price" => Changed.Price,
                _ => Changed.Date
            });
            Assert.Equal(Changed, app.ReadProfileDraft());
            await app.SaveProfileAsync();
            await app.ReopenAsync();
            Assert.Equal([before[0], Updated(target)], app.VisibleOrchids);
        });
}
