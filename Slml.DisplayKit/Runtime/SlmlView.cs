using System;
using System.Collections.Generic;
using DisplayKit.Interfaces;

namespace Slml.DisplayKit.Runtime;

/// <summary>
/// A handle to a spawned DisplayKit canvas. Use it on the game thread.
/// </summary>
public sealed class SlmlView : IDisposable
{
    private readonly ViewInstanceManager _owner;

    internal SlmlView(ViewInstanceManager owner, SlmlViewInstance instance)
    {
        _owner = owner;
        Instance = instance;
    }

    internal SlmlViewInstance Instance { get; }

    /// <summary>
    /// Reevaluates bindings, conditions, and lists. Structural changes replace the canvas and its element references
    /// after any configured exit fades finish.
    /// </summary>
    public void Refresh() => Instance.Refresh();

    /// <summary>
    /// Enables automatic refresh. Dispose the token to stop observing while keeping the view open.
    /// </summary>
    public IDisposable Subscribe() => Instance.Subscribe();

    /// <summary>
    /// Finds the first active match for a case-sensitive SLML Id. Look it up again after structural changes.
    /// </summary>
    public IDisplayElement? FindElement(string id) => Instance.FindElement(id);

    /// <summary>
    /// Returns a read-only snapshot of all active matches in render order. Look them up again after structural changes.
    /// </summary>
    public IReadOnlyList<IDisplayElement> FindElements(string id) => Instance.FindElements(id);

    /// <summary>
    /// Unregisters the instance, detaches its bindings, and destroys the canvas.
    /// </summary>
    public void Dispose() => _owner.Destroy(Instance);
}
