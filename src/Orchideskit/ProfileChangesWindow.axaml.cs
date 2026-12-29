using Avalonia.Controls;
using Avalonia.Input;

namespace Orchideskit;

internal enum ProfileChoice { Cancel, Save, Discard }

public partial class ProfileChangesWindow : Window
{
    public ProfileChangesWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => CancelAction.Focus(NavigationMethod.Tab);
        SaveAction.Click += (_, _) => Close(ProfileChoice.Save);
        DiscardAction.Click += (_, _) => Close(ProfileChoice.Discard);
        CancelAction.Click += (_, _) => Close(ProfileChoice.Cancel);
    }

    internal Task<ProfileChoice> Ask(Window owner, Orchid original, Orchid? destination, bool closeApp)
    {
        var next = closeApp ? "closing Orchideskit" : "closing the editor";
        if (destination is not null)
            next = $"opening {destination.Name} #{destination.Id}";
        Question.Text = $"Save changes to {original.Name} #{original.Id} before {next}?";
        RequestedThemeVariant = owner.RequestedThemeVariant;
        return ShowDialog<ProfileChoice>(owner);
    }
}
