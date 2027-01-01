using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;

namespace Orchideskit;

internal sealed partial class ProfileAlbum
{
    private void SetGrid(bool grid)
    {
        Gallery.IsVisible = grid;
        if (!grid && ShowingEvents)
            ClearTiles();
        Stage.IsVisible = Commands.IsVisible = !grid;
        Caption.IsVisible = !grid && !string.IsNullOrEmpty(Caption.Text);
        ToggleGallery.IsVisible = Previous.IsVisible = Next.IsVisible = PhotoCount > 1;
        Previous.IsEnabled = PhotoIndex > 0;
        Next.IsEnabled = PhotoIndex + 1 < PhotoCount;
        Position.Text = grid ? $"{PhotoCount} photos" : $"{PhotoIndex + 1} of {PhotoCount}";
        var gallery = ShowingEvents ? "Gallery for this event" : "Gallery for profile photos";
        var hint = grid ? "Show selected photo" : gallery;
        AutomationProperties.SetName(ToggleGallery, hint);
        ToolTip.SetTip(ToggleGallery, hint);
        if (!_opening)
            PicturesRequested?.Invoke();
    }

    private void ClearTiles()
    {
        Tiles.ClearValue(KeyboardNavigation.TabOnceActiveElementProperty);
        Tiles.Children.Clear();
    }

    internal void RevealSelectedTile()
    {
        if (!EnterScreen.IsFocused || !Gallery.IsEffectivelyVisible || Gallery.Viewport.Height <= 0)
            return;

        // Arrowing through tiles does not change the picture. Scroll only the inner
        // gallery and keep focus and the outer reading position on Full screen.
        var tile = Tiles.Children[PhotoIndex].Bounds;
        var top = Tiles.Margin.Top + tile.Top;
        var room = Math.Max(0, Gallery.Viewport.Height - tile.Height);
        var y = Math.Clamp(Gallery.Offset.Y, top - room, top);
        Gallery.Offset = new Vector(0, y);
    }

    private Button CreateTile(int index)
    {
        Control thumbnail;
        string caption;
        string name;
        if (Rows.SelectedItem is EventDate date)
        {
            // History owns these images. Bind only while this event's gallery is mounted.
            var picture = date.Pictures[index];
            thumbnail = new ContentControl { Classes = { "eventThumbnail" }, Content = picture };
            caption = picture.Caption.Length == 0 ? picture.Number : picture.Caption;
            name = $"{picture.Label}, {index + 1} of {PhotoCount}, Event #{picture.Photo.EventId}";
        }
        else
        {
            var row = Photos[index];
            thumbnail = row.CreateThumbnail();
            caption = row.Photo.Caption.Length == 0 ? $"Photo #{row.Photo.Id}" : row.Photo.Caption;
            name = $"{row.Number.Text}, {row.DateLabel.Text}, {row.Photo.Caption}".TrimEnd(' ', ',');
        }
        thumbnail.Width = thumbnail.Height = 192;
        AutomationProperties.SetAccessibilityView(thumbnail, AccessibilityView.Raw);
        var label = new TextBlock
        {
            Text = $"{index + 1} · {caption}",
            TextWrapping = TextWrapping.Wrap,
            MaxLines = 2,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(6, 4)
        };
        var tile = new Button
        {
            Classes = { "tile" },
            Content = new StackPanel { Width = 192, Children = { thumbnail, label } }
        };
        AutomationProperties.SetName(tile, name);
        return tile;
    }

    private void ToggleGrid()
    {
        if (Gallery.IsVisible)
        {
            ShowInViewer(PhotoIndex);
            return;
        }

        if (Tiles.Children.Count == 0)
        {
            for (var index = 0; index < PhotoCount; index++)
                Tiles.Children.Add(CreateTile(index));
        }
        for (var index = 0; index < Tiles.Children.Count; index++)
            Tiles.Children[index].Classes.Set("picked", index == PhotoIndex);

        if (LoadingOriginal)
            ResetInspection(showPreview: true);
        SetGrid(true);
        UpdateLayout();
        FocusControl(Tiles.Children[PhotoIndex]);
    }

    private void PickTile(object? sender, RoutedEventArgs e)
    {
        if (!Gallery.IsVisible || e.Source is not Button tile)
            return;
        var index = Tiles.Children.IndexOf(tile);
        if (index < 0 || index >= PhotoCount)
            return;
        if (index == PhotoIndex)
            ResetInspection(showPreview: true);
        ShowInViewer(index);
    }

    private void ShowInViewer(int index)
    {
        if (index == PhotoIndex)
            SetGrid(false);
        else
            SelectPicture(index);
        UpdateLayout();
        FocusControl(Next.IsEnabled ? Next : Previous);
    }

    private void NavigateTiles(KeyEventArgs e)
    {
        if (e.Source is not Button tile || !Tiles.Children.Contains(tile))
            return;

        var tiles = Tiles.Children;
        var columns = tiles.TakeWhile(item => item.Bounds.Top < tiles[0].Bounds.Bottom).Count();
        var delta = e.Key switch
        {
            Key.Up => -columns,
            Key.Down => columns,
            Key.Left => -1,
            Key.Right => 1,
            _ => 0
        };
        if (delta == 0)
            return;

        e.Handled = true;
        var target = tiles.IndexOf(tile) + delta;
        if (target >= 0 && target < tiles.Count)
            FocusControl(tiles[target]);
    }
}
