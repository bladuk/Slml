using System.Collections.ObjectModel;

namespace Slml.Examples.TestLab.Models;

internal sealed class RowGroupModel(string name, params DemoRow[] rows) : ObservableModel
{
    private ObservableCollection<DemoRow> _rows = new(rows);

    public string Name { get; } = name;
    public ObservableCollection<DemoRow> Rows { get => _rows; set => Set(ref _rows, value); }
}
