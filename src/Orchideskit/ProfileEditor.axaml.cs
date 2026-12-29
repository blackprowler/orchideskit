using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Orchideskit;

public partial class ProfileEditor : UserControl
{
    public ProfileEditor()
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

    internal ProfileEditor(Orchid original, IEnumerable<Orchid> plants) : this()
    {
        DataContext = original;
        SellerInput.ItemsSource = Orchid.SellerNames(plants);
    }

    // The local data context stays on the saved plant even while the list selection changes.
    internal Orchid Original => (Orchid)DataContext!;

    internal bool HasChanges =>
        NameInput.Text != Original.Name || !Equals(ClassificationInput.SelectedItem, Original.Classification) ||
        (SellerInput.Text ?? "") != Original.Seller || (PriceInput.Text ?? "") != (Original.PurchasePriceText ?? "") ||
        (DateInput.Text ?? "") != (Original.AcquisitionDate ?? "") || (NotesInput.Text ?? "") != Original.Notes;

    private void FocusName(object? sender, RoutedEventArgs e)
    {
        NameInput.Focus();
        NameInput.SelectAll();
    }

    internal Orchid? ReadDraft()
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

        return Original with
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
}
