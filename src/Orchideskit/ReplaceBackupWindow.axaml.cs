using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Orchideskit;

public partial class ReplaceBackupWindow : Window
{
    public ReplaceBackupWindow()
    {
        InitializeComponent();
        Opened += (_, _) => Cancel.Focus();
        Cancel.Click += (_, _) => Close(false);
    }

    public Task<bool> Confirm(Window owner, string path)
    {
        Destination.Text = path;
        return ShowDialog<bool>(owner);
    }

    private void Replace(object? sender, RoutedEventArgs e) => Close(true);
}
