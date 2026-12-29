using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Orchideskit;

public partial class TimelineRow : UserControl
{
    public TimelineRow() => InitializeComponent();

    public static FuncValueConverter<string, bool> IsDivision { get; } = new(kind => kind == "Division");

    public static FuncValueConverter<string, Geometry> EventIcon { get; } = new(kind =>
        StreamGeometry.Parse(kind switch
        {
            "Bloom" => "M7 6a3 3 0 1 1 6 0 3.2 3.2 0 1 1 2 6 3.1 3.1 0 1 1-5 3 3.1 3.1 0 1 1-5-3 3.2 3.2 0 1 1 2-6Z M8 10a2 2 0 1 0 4 0a2 2 0 1 0-4 0",
            "Repotting" => "M10 11V9Q3 9 3 3Q10 3 10 9Q10 3 17 2Q17 9 10 9 M4 11H16L14 18H6Z",
            "Fertilizing" => "M10 2Q4 10 4 12A6 6 0 0 0 16 12Q16 10 10 2Z M7 12Q7 15 10 15",
            "Division" => "M10 18V10M10 10L4 4M10 10L16 4M4 9V4H9M11 4H16V9",
            "General note" => "M4 2H16V18H4Z M7 6H13 M7 10H13 M7 14H10",
            "Pest control" => "M10 2Q13 4 17 5V9Q17 15 10 18Q3 15 3 9V5Q7 4 10 2Z M7 10L9 12 13 8",
            "Restored" => "M7 3L2 8L7 13 M2 8H12A5 5 0 0 1 12 18H10",
            _ => "M2 3H18V7H2Z M4 7V17H16V7 M8 10H12"
        }));
}
