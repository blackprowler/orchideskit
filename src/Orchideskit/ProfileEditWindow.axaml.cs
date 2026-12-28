using System.Data.Common;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Orchideskit;

public partial class ProfileEditWindow : Window
{
    public required OrchidStore Store { get; init; }

    public ProfileEditWindow()
    {
        InitializeComponent();
        ClassificationInput.ItemsSource = Enum.GetValues<Classification>();
        Fields.SizeChanged += (_, e) =>
        {
            // Keep the focused notes field and its label above wrapped save feedback.
            var available = e.NewSize.Height - NotesLabel.Bounds.Height - 12;
            NotesInput.MaxHeight = Math.Clamp(available, 36, 220);
            NotesInput.MinHeight = Math.Min(108, NotesInput.MaxHeight);
        };
    }

    internal ProfileEditWindow(IEnumerable<Orchid> plants) : this() =>
        SellerInput.ItemsSource = Orchid.SellerNames(plants);

    private void FocusName(object? sender, RoutedEventArgs e)
    {
        NameInput.Focus();
        NameInput.SelectAll();
    }

    private Orchid? ReadDraft(Orchid plant)
    {
        var name = NameInput.Text;
        if (string.IsNullOrWhiteSpace(name))
            return Reject(NameInput, "Enter an orchid name.");
        if (ClassificationInput.SelectedItem is not Classification classification)
            return Reject(ClassificationInput, "Choose a classification or select Unspecified.");
        if (!Orchid.TryParsePurchasePrice(PriceInput.Text, out var cents))
            return Reject(PriceInput, "Enter zero or a positive price with up to two decimal places, like 12,50 or 12.50.");

        var date = string.IsNullOrWhiteSpace(DateInput.Text) ? null : DateInput.Text.Trim();
        if (!Orchid.IsValidAcquisitionDate(date, DateOnly.FromDateTime(DateTime.Today)))
            return Reject(DateInput, "Enter a valid acquisition date no later than today. Use 2022, 2022-03 or 2022-03-15.");

        return plant with
        {
            Name = name,
            Classification = classification,
            Seller = SellerInput.Text ?? "",
            PurchasePriceCents = cents,
            AcquisitionDate = date,
            Notes = NotesInput.Text ?? ""
        };
    }

    private Orchid? Reject(Control field, string feedback)
    {
        Message.Text = feedback;
        field.Focus(NavigationMethod.Tab);
        return null;
    }

    private async void Save(object? sender, RoutedEventArgs e)
    {
        if (!Entry.IsEnabled || DataContext is not Orchid plant || ReadDraft(plant) is not { } draft)
            return;

        Entry.IsEnabled = false;
        Message.Text = "Saving…";
        Orchid? saved = null;
        try
        {
            saved = await Task.Run(() => Store.SaveProfile(draft));
            if (saved is null)
                Message.Text = $"Orchid #{plant.Id} wasn’t found. Cancel and reopen your collection.";
        }
        catch (Exception ex) when (ex is DbException or IOException or UnauthorizedAccessException)
        {
            Message.Text = $"Couldn’t save the profile for #{plant.Id}. Check access to the data folder and try again.";
        }
        Entry.IsEnabled = true;
        if (saved is not null)
            Close(saved);
        else
            SaveAction.Focus(NavigationMethod.Tab);
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (!Entry.IsEnabled)
            e.Cancel = true;
    }

    private void Cancel(object? sender, RoutedEventArgs e) => Close();
}
