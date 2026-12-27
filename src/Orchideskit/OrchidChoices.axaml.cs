using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Orchideskit;

public partial class OrchidChoices : UserControl
{
    public OrchidChoices()
    {
        InitializeComponent();
        Scroll.SizeChanged += (_, _) => Rows.Children.FirstOrDefault(row => row.IsFocused)?.BringIntoView();
    }

    public event Action<Orchid, bool>? ChoiceChanged;

    public void ClearChoices()
    {
        Rows.ClearValue(KeyboardNavigation.TabOnceActiveElementProperty);
        Rows.Children.Clear();
        Scroll.ScrollToHome();
    }

    public void ShowPlants(IEnumerable<Orchid> plants, Func<long, bool> isChecked)
    {
        ClearChoices();
        foreach (var plant in plants)
        {
            var choice = new CheckBox { Content = plant, IsChecked = isChecked(plant.Id) };
            AutomationProperties.SetName(choice, $"{plant.Name}, ID {plant.Id}");
            AutomationProperties.SetHelpText(choice, plant.Notes);
            choice.Click += Toggle;
            Rows.Children.Add(choice);
        }
    }

    private void Toggle(object? sender, RoutedEventArgs e)
    {
        if (sender is CheckBox { Content: Orchid plant } choice)
            ChoiceChanged?.Invoke(plant, choice.IsChecked == true);
    }

    public void SetChecked(long id, bool value)
    {
        foreach (var row in Rows.Children)
        {
            if (row is CheckBox { Content: Orchid plant } choice && plant.Id == id)
            {
                choice.IsChecked = value;
                return;
            }
        }
    }

    private void Navigate(object? sender, KeyEventArgs e)
    {
        if (e.Source is not CheckBox current || e.KeyModifiers != KeyModifiers.None)
            return;

        var index = Rows.Children.IndexOf(current);
        var target = e.Key switch
        {
            Key.Up => index - 1,
            Key.Down => index + 1,
            Key.Home => 0,
            Key.End => Rows.Children.Count - 1,
            _ => index
        };
        if (target == index)
            return;
        e.Handled = true;
        if (target >= 0 && target < Rows.Children.Count)
            Rows.Children[target].Focus(NavigationMethod.Directional);
    }
}
