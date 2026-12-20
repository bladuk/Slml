namespace Slml.Examples.TestLab.Models;

internal sealed class DemoRow(string name, double score, bool visible = true) : ObservableModel
{
    private string _name = name;

    public string Name { get => _name; set => Set(ref _name, value); }
    public double Score { get; } = score;
    public bool Visible { get; } = visible;
}
