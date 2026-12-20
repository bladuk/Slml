using System;
using System.Collections.Generic;
using System.Linq;
using DisplayKit.Interfaces;
using LabApi.Features.Wrappers;
using Slml.Core.Binding;
using Slml.Core.Compilation;
using Slml.DisplayKit.Rendering;

namespace Slml.DisplayKit.Runtime;

/// <summary>Owns shared and per-player views. Call its methods on the game thread.</summary>
public sealed class ViewInstanceManager : IDisposable
{
    private readonly Dictionary<SlmlViewInstance, uint?> _instances = new();
    private readonly Func<TimeSpan>? _getTime;
    private bool _disposed;

    public ViewInstanceManager()
    {
    }

    internal ViewInstanceManager(Func<TimeSpan> getTime)
    {
        _getTime = getTime;
    }

    /// <summary>Spawns one canvas for current and future players using only Global bindings.</summary>
    public SlmlView SpawnGlobal(SlmlBlueprint blueprint, object? globalContext = null)
    {
        ThrowIfDisposed();
        if (blueprint is null)
            throw new ArgumentNullException(nameof(blueprint));

        if (blueprint.FirstPlayerLoop is { } loop)
            throw new InvalidOperationException($"{loop.Location} Collection '{loop.Source.Path}' requires SpawnFor.");
        if (blueprint.FirstPlayerBinding is { Binding: { } binding } style)
            throw new InvalidOperationException($"{style.Location} Binding '{binding.Path}' requires SpawnFor.");
        if (blueprint.FirstPlayerContentTemplate is { ContentTemplate: { } template } content)
            throw new InvalidOperationException($"{content.Location} Binding '{template.Text}' requires SpawnFor.");
        if (blueprint.FirstPlayerCondition is { Expression: { } expression } condition)
            throw new InvalidOperationException($"{condition.Location} Condition '{expression.Text}' requires SpawnFor.");
        if (blueprint.FirstPlayerPropLocation is { } propLocation)
            throw new InvalidOperationException($"{propLocation} Component prop binding requires SpawnFor.");

        return Spawn(blueprint, new BindingContext(globalContext), connectionId: null, playerNetworkId: null);
    }

    /// <summary>Spawns a canvas for one connected player and uses that player as the Player binding root.</summary>
    public SlmlView SpawnFor(SlmlBlueprint blueprint, Player player, object? globalContext = null, object? localContext = null)
    {
        ThrowIfDisposed();
        if (blueprint is null)
            throw new ArgumentNullException(nameof(blueprint));

        if (player is null)
            throw new ArgumentNullException(nameof(player));

        if (player.IsDestroyed || player.ConnectionToClient is not { } connection)
            throw new ArgumentException("The canvas recipient must be a connected player.", nameof(player));

        return Spawn(blueprint, new BindingContext(globalContext, player, localContext), connection.connectionId, player.NetworkId);
    }

    /// <summary>Finds an element in a view owned by this manager.</summary>
    public IDisplayElement? FindElement(SlmlView view, string id)
    {
        if (view is null)
            throw new ArgumentNullException(nameof(view));

        return _instances.ContainsKey(view.Instance) ? view.FindElement(id) : null;
    }

    /// <summary>Returns active matches in render order for a view owned by this manager.</summary>
    public IReadOnlyList<IDisplayElement> FindElements(SlmlView view, string id)
    {
        if (view is null)
            throw new ArgumentNullException(nameof(view));

        return _instances.ContainsKey(view.Instance) ? view.FindElements(id) : Array.Empty<IDisplayElement>();
    }

    /// <summary>Destroys this manager's views for a departing player's NetworkId.</summary>
    public void DestroyFor(uint playerNetworkId) =>
        DestroyInstances(_instances.Where(entry => entry.Value == playerNetworkId).Select(entry => entry.Key).ToArray());

    /// <summary>Destroys all current views and keeps the manager available for the next round.</summary>
    public void Clear() => DestroyInstances(_instances.Keys.ToArray());

    /// <summary>Destroys all views and closes the manager to new spawns.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        Clear();
    }

    internal void Destroy(SlmlViewInstance instance)
    {
        if (_instances.Remove(instance))
            instance.Dispose();
    }

    private SlmlView Spawn(SlmlBlueprint blueprint, BindingContext context, int? connectionId, uint? playerNetworkId)
    {
        var instance = DisplayKitRenderer.Spawn(blueprint, context, connectionId, _getTime);
        if (_disposed)
        {
            instance.Dispose();
            ThrowIfDisposed();
        }

        _instances.Add(instance, playerNetworkId);
        return new SlmlView(this, instance);
    }

    private void DestroyInstances(SlmlViewInstance[] instances)
    {
        List<Exception>? errors = null;
        foreach (var instance in instances)
        {
            try
            {
                Destroy(instance);
            }
            catch (Exception error)
            {
                errors ??= new List<Exception>();
                errors.Add(error);
            }
        }

        if (errors is not null)
            throw new AggregateException("SLML failed to destroy one or more views.", errors);
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(ViewInstanceManager));
    }
}
