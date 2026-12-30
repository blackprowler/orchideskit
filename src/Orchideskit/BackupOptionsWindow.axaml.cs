using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Orchideskit;

public partial class BackupOptionsWindow : Window
{
    private (Key Key, Button Action)? _pending;

    public BackupOptionsWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => IncludePhotos.Focus(NavigationMethod.Tab);
        CancelAction.Click += (_, _) => Finish(CancelAction);
        ChooseFile.Click += (_, _) => Finish(ChooseFile);
        AddHandler(KeyDownEvent, PressAction, RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, ReleaseAction, RoutingStrategies.Tunnel);
        Deactivated += (_, _) => _pending = null;
    }

    // Keep the entire keystroke in this dialog. A held Enter or Escape must not
    // reach the file picker or the collection when focus returns there.
    private void PressAction(object? sender, KeyEventArgs e)
    {
        var action = e.Key switch
        {
            Key.Escape => CancelAction,
            Key.Enter when ChooseFile.IsFocused => ChooseFile,
            Key.Enter when CancelAction.IsFocused => CancelAction,
            _ => null
        };
        if (action is null || e.KeyModifiers != KeyModifiers.None)
            return;

        e.Handled = true;
        _pending = (e.Key, action);
    }

    private void ReleaseAction(object? sender, KeyEventArgs e)
    {
        if (_pending is not { } pressed || pressed.Key != e.Key)
            return;

        e.Handled = true;
        _pending = null;
        if (pressed.Key == Key.Escape || pressed.Action.IsFocused)
            Finish(pressed.Action);
    }

    private void Finish(Button action) => Close(action == ChooseFile ? IncludePhotos.IsChecked : null);
}
