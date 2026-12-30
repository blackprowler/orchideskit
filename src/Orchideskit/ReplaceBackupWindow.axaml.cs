using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Orchideskit;

public partial class ReplaceBackupWindow : Window
{
    public ReplaceBackupWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => Cancel.Focus(NavigationMethod.Tab);
        Cancel.Click += (_, _) => Close(false);
    }

    public Task<bool> Confirm(Window owner, string path)
    {
        RequestedThemeVariant = owner.RequestedThemeVariant;
        Destination.Text = path;
        return ShowDialog<bool>(owner);
    }

    internal Task<bool> ConfirmRecovery(Window owner, RecoveryPlan review, bool damaged)
    {
        Title = "Replace collection?";
        var mode = review.IncludePhotos
            ? "This backup includes photos. "
            : "This backup has no photos. You’ll have empty albums and no main pictures. ";
        var safeguard = (damaged, review.Missing) switch
        {
            (true, _) => "The damaged collection and its files will be kept for repair. Undo is unavailable.",
            (_, not null) => "Original photos are missing. Replacing the collection will lose these photos. " +
                "We’ll keep the remaining files and records for repair. You can’t undo this recovery.",
            _ => "Orchideskit will save and check a safety backup of your current collection first."
        };
        Prompt.Text = mode + "Replace all orchids, including the archive and history? " + safeguard;
        ConfirmAction.Content = "Replace collection";
        return Confirm(owner, review.Path);
    }

    internal Task ShowSafetyCopy(Window owner, string path, bool repair)
    {
        RequestedThemeVariant = owner.RequestedThemeVariant;
        Title = "Collection recovered";
        Prompt.Text = repair
            ? "The damaged or incomplete collection and its files were kept here for repair only. Undo is unavailable."
            : "To undo this recovery, choose More → Recover and open this safety backup of your previous collection.";
        if (repair)
            AutomationProperties.SetName(SafetyPath, "Collection kept for repair");
        SafetyPath.IsVisible = true;
        SafetyPath.Text = path;
        ConfirmAction.IsVisible = false;
        Cancel.Content = "Close";
        return ShowDialog<bool>(owner);
    }

    private void Replace(object? sender, RoutedEventArgs e) => Close(true);
}
