using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Orchideskit;

public partial class SelectionReview : UserControl
{
    private readonly ObservableCollection<Orchid> _selected = [];
    private (Orchid Plant, int Index)? _removed;

    public SelectionReview()
    {
        InitializeComponent();
        Selected.ItemsSource = _selected;
    }

    public event Action<long, bool>? ReviewChanged;

    internal IReadOnlyList<Orchid> CheckedPlants => _selected;

    internal static string Quantity(int count) => count == 1 ? "1 orchid" : $"{count} orchids";

    public bool Contains(long id) => IndexOf(id) >= 0;

    private int IndexOf(long id)
    {
        for (var i = 0; i < _selected.Count; i++)
            if (_selected[i].Id == id)
                return i;
        return -1;
    }

    public void SetChecked(Orchid plant, bool value)
    {
        var index = IndexOf(plant.Id);
        if (value && index < 0)
            _selected.Add(plant);
        else if (!value && index >= 0)
            _selected.RemoveAt(index);
        UpdateTotal();
    }

    public void ClearSelection()
    {
        _selected.Clear();
        UpdateTotal();
        Scroll.ScrollToHome();
    }

    private void Remove(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: Orchid plant })
            return;

        var index = IndexOf(plant.Id);
        _selected.RemoveAt(index);
        UpdateTotal((plant, index));
        ReviewChanged?.Invoke(plant.Id, false);
        Undo.Focus(NavigationMethod.Tab);
    }

    private void UndoRemoval(object? sender, RoutedEventArgs e)
    {
        if (_removed is not { } last)
            return;

        _selected.Insert(last.Index, last.Plant);
        UpdateTotal();
        ReviewChanged?.Invoke(last.Plant.Id, true);
    }

    private void UpdateTotal((Orchid Plant, int Index)? removed = null)
    {
        _removed = removed;
        Undo.IsVisible = removed.HasValue;
        Total.Text = $"{_selected.Count} selected";
        AddEvent.IsEnabled = _selected.Count > 0;
        AddEvent.Content = AddEvent.IsEnabled ? $"Add event to {Quantity(_selected.Count)}" : "Add event";
    }
}
