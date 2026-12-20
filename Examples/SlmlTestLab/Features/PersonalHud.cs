using System;
using Slml.DisplayKit.Runtime;
using Slml.Examples.TestLab.Models;

namespace Slml.Examples.TestLab.Features;

internal sealed class PersonalHud : IDisposable
{
    private IDisposable? _subscription;
    private object? _capturedCounter;

    public PersonalHud(PersonalHudModel model, SlmlView view)
    {
        Model = model;
        View = view;
        Observe(true);
    }

    public PersonalHudModel Model { get; }
    public SlmlView View { get; }

    public void Observe(bool enabled)
    {
        if (enabled)
        {
            _subscription ??= View.Subscribe();
            return;
        }

        _subscription?.Dispose();
        _subscription = null;
    }

    public bool Capture()
    {
        _capturedCounter = View.FindElement("Counter");
        return _capturedCounter is not null;
    }

    public string Status(ViewInstanceManager views)
    {
        var counter = views.FindElement(View, "Counter");
        var captured = _capturedCounter is null ? "none" : ReferenceEquals(_capturedCounter, counter) ? "same" : "replaced or absent";
        var groups = views.FindElements(View, "Group.Title").Count;
        var rows = View.FindElements("Group.Row").Count;
        var branch = View.FindElement("Waiting") is not null ? "0"
            : View.FindElement("Working") is not null ? "1"
            : View.FindElement("Complete") is not null ? "2" : "absent";

        return $"Canvas mounted={counter is not null}, observing={_subscription is not null}, "
            + $"groups={groups}, visible rows={rows}, branch={branch}, "
            + $"layout probe in tree={View.FindElement("LayoutProbe") is not null}, captured counter={captured}.";
    }

    public void Dispose()
    {
        _capturedCounter = null;
        _subscription = null;
        View.Dispose();
    }
}
