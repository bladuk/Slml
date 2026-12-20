namespace Slml.Examples.TestLab.Models;

internal sealed class GlobalHudModel : ObservableModel
{
    private bool _visible = true;
    private bool _showNotice;
    private int _counter;

    public bool Visible { get => _visible; set => Set(ref _visible, value); }
    public bool ShowNotice { get => _showNotice; set => Set(ref _showNotice, value); }
    public int Counter { get => _counter; set => Set(ref _counter, value); }
}
