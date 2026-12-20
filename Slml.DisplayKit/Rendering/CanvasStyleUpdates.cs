using System;
using System.Collections.Generic;
using DisplayKit.Elements;
using DisplayKit.Enums;
using DisplayKit.Interfaces;
using LabApi.Features.Console;
using Mirror;

namespace Slml.DisplayKit.Rendering;

internal sealed class CanvasStyleUpdates(DisplayCanvas canvas) : IDisposable
{
    private readonly Dictionary<(IDisplayElement Element, string Name), object?> _pending = new();
    private bool _watching;

    public void Apply(IDisplayElement element, string name, object? value)
    {
        var property = PropertyApplicator.For(name);
        property.Apply(element, value);

        if (!canvas.Observers.ContainsValue(ObserverStatus.Constructing))
        {
            StopWatching();
            return;
        }

        _pending[(element, name)] = value;

        if (_watching)
            return;

        canvas.OnPlayerCanvasConstructed += OnConstructed;
        _watching = true;
    }

    public void Dispose() => StopWatching();

    private void StopWatching()
    {
        if (!_watching)
            return;

        _watching = false;
        canvas.OnPlayerCanvasConstructed -= OnConstructed;
        _pending.Clear();
    }

    private void OnConstructed(NetworkConnectionToClient connection)
    {
        if (!_watching)
            return;

        // DisplayKit broadcasts dirty writes only after the observer acknowledges construction.
        foreach (var entry in _pending)
        {
            try
            {
                PropertyApplicator.For(entry.Key.Name).Apply(entry.Key.Element, entry.Value);
            }
            catch (Exception error)
            {
                Logger.Error($"SLML could not synchronize a canvas style with observer {connection.connectionId}. {error}");
            }
        }

        if (!canvas.Observers.ContainsValue(ObserverStatus.Constructing))
            StopWatching();
    }
}
