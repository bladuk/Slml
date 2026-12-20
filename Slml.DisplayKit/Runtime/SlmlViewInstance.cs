using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Runtime.ExceptionServices;
using DisplayKit.Elements;
using DisplayKit.Interfaces;
using LabApi.Features.Console;
using Slml.Core.Binding;
using Slml.DisplayKit.Binding;
using Slml.DisplayKit.Rendering;

namespace Slml.DisplayKit.Runtime;

internal sealed class SlmlViewInstance : IDisposable
{
    private readonly Dictionary<string, IDisplayElement> _elements;
    private readonly int[] _bindingIndexes;
    private readonly StructuralRenderState? _structuralRenderState;
    private DisplayCanvas? _canvas;
    private DisplayKitBindingTarget[] _bindings;
    private BindingContext? _context;
    private BindingSubscription? _subscription;
    private bool _refreshing;

    public SlmlViewInstance(DisplayCanvas canvas, Dictionary<string, IDisplayElement> elements,
        DisplayKitBindingTarget[] bindings, BindingContext context)
    {
        _canvas = canvas;
        _elements = elements;
        _bindings = bindings;
        _context = context;
        _bindingIndexes = Enumerable.Range(0, bindings.Length).ToArray();
    }

    public SlmlViewInstance(StructuralRenderState structuralRenderState, BindingContext context)
    {
        _structuralRenderState = structuralRenderState;
        _context = context;
        _elements = new Dictionary<string, IDisplayElement>(StringComparer.Ordinal);
        _bindings = [];
        _bindingIndexes = [0];
    }

    internal bool HasCanvas => _structuralRenderState?.HasCanvas ?? _canvas is not null;

    public IDisplayElement? FindElement(string id) => _structuralRenderState != null
        ? _structuralRenderState.FindElements(id).FirstOrDefault()
        : _elements.TryGetValue(id, out var element) ? element : null;

    public IReadOnlyList<IDisplayElement> FindElements(string id)
    {
        if (_structuralRenderState != null)
            return _structuralRenderState.FindElements(id);

        return _elements.TryGetValue(id, out var element) ? Array.AsReadOnly([element]) : Array.Empty<IDisplayElement>();
    }

    public void Refresh()
    {
        Refresh(_bindingIndexes);
        _subscription?.ClearRetry();
    }

    public IDisposable Subscribe()
    {
        if (_context is null)
            throw new ObjectDisposedException(nameof(SlmlView));

        if (_subscription is not null)
            throw new InvalidOperationException("This SLML view already has a binding subscription.");

        _subscription = new BindingSubscription(this);
        return _subscription;
    }

    public void Dispose()
    {
        if (_context is null)
            return;

        var canvas = _canvas;
        _canvas = null;
        _context = null;
        _bindings = Array.Empty<DisplayKitBindingTarget>();
        _elements.Clear();
        try
        {
            _subscription?.Dispose();
        }
        finally
        {
            _structuralRenderState?.Dispose();
            canvas?.Destroy();
        }
    }

    private void Refresh(int[] indexes)
    {
        if (_context is not { } context)
            throw new ObjectDisposedException(nameof(SlmlView));

        if (_refreshing)
            throw new InvalidOperationException("An SLML view cannot refresh inside its own binding evaluation.");

        _refreshing = true;
        try
        {
            if (_structuralRenderState != null)
            {
                if (_subscription is { } observer)
                    observer.RefreshStructure(_structuralRenderState, context);
                else
                    _structuralRenderState.Refresh(context, null);

                return;
            }

            var bindings = _bindings;
            var subscription = _subscription;
            var values = new object?[indexes.Length];
            InvalidOperationException? failure = null;

            for (var index = 0; index < indexes.Length && _canvas is not null; index++)
            {
                var bindingIndex = indexes[index];
                var binding = bindings[bindingIndex];

                try
                {
                    values[index] = subscription is null
                        ? binding.Evaluate(context, null)
                        : subscription.Evaluate(bindingIndex, binding, context);
                }
                catch (InvalidOperationException error) when (subscription is not null)
                {
                    failure ??= error;
                }
            }

            if (failure is not null)
                ExceptionDispatchInfo.Capture(failure).Throw();

            for (var index = 0; index < indexes.Length && _canvas is not null; index++)
                bindings[indexes[index]].ApplyIfChanged(values[index]);
        }
        finally
        {
            _refreshing = false;
        }
    }

    private sealed class BindingSubscription : IDisposable
    {
        private readonly object _lock = new();
        private readonly Dictionary<INotifyPropertyChanged, Dictionary<string, HashSet<int>>> _dependents = new(ReferenceComparer<INotifyPropertyChanged>.Instance);
        private readonly HashSet<int> _pending;
        private readonly Dictionary<INotifyPropertyChanged, HashSet<string>>?[] _bindingDependencies;
        private readonly Dictionary<INotifyPropertyChanged, HashSet<string>> _successfulStructuralDependencies = new(ReferenceComparer<INotifyPropertyChanged>.Instance);
        private readonly HashSet<INotifyCollectionChanged> _collections = new(ReferenceComparer<INotifyCollectionChanged>.Instance);
        private readonly HashSet<INotifyCollectionChanged> _successfulCollections = new(ReferenceComparer<INotifyCollectionChanged>.Instance);
        private INotifyPropertyChanged? _attachingProperty;
        private INotifyCollectionChanged? _attachingCollection;
        private SlmlViewInstance? _instance;
        private int[] _retry = Array.Empty<int>();

        public BindingSubscription(SlmlViewInstance instance)
        {
            _instance = instance;
            _pending = new HashSet<int>(instance._bindingIndexes);
            _bindingDependencies = new Dictionary<INotifyPropertyChanged, HashSet<string>>?[instance._bindingIndexes.Length];
            StaticUnityMethods.OnUpdate += OnUpdate;
        }

        public object? Evaluate(int index, DisplayKitBindingTarget binding, BindingContext context)
            => Evaluate(index, observe => binding.Evaluate(context, observe), false);

        public void RefreshStructure(StructuralRenderState state, BindingContext context)
        {
            var observed = new HashSet<INotifyCollectionChanged>(ReferenceComparer<INotifyCollectionChanged>.Instance);
            var succeeded = false;

            try
            {
                Evaluate(0, observe =>
                {
                    state.Refresh(context, observe, source =>
                    {
                        if (observed.Add(source))
                            WatchCollection(source);
                    });
                    return null;
                }, true);

                succeeded = true;
            }
            finally
            {
                if (_instance is not null)
                    UpdateCollections(observed, succeeded);
            }
        }

        private object? Evaluate(int index, Func<Action<INotifyPropertyChanged, string>, object?> evaluate, bool retainOnFailure)
        {
            var observed = new Dictionary<INotifyPropertyChanged, HashSet<string>>(ReferenceComparer<INotifyPropertyChanged>.Instance);
            var succeeded = false;

            try
            {
                var result = evaluate((source, propertyName) =>
                {
                    if (!observed.TryGetValue(source, out var names))
                    {
                        names = new HashSet<string>(StringComparer.Ordinal);
                        observed.Add(source, names);
                    }

                    if (names.Add(propertyName))
                        WatchBeforeReading(source, propertyName, index);
                });

                succeeded = true;
                return result;
            }
            finally
            {
                if (retainOnFailure && _instance is not null && succeeded)
                {
                    _successfulStructuralDependencies.Clear();

                    foreach (var entry in observed)
                        _successfulStructuralDependencies.Add(entry.Key, entry.Value);
                }

                if (!succeeded && retainOnFailure)
                {
                    foreach (var entry in _successfulStructuralDependencies)
                    {
                        if (!observed.TryGetValue(entry.Key, out var names))
                        {
                            names = new HashSet<string>(StringComparer.Ordinal);
                            observed.Add(entry.Key, names);
                        }

                        names.UnionWith(entry.Value);
                    }
                }

                UpdateDependencies(index, observed);
            }
        }

        public void ClearRetry() => _retry = Array.Empty<int>();

        public void Dispose()
        {
            if (_instance is not { } instance)
                return;

            _instance = null;
            instance._subscription = null;
            StaticUnityMethods.OnUpdate -= OnUpdate;
            INotifyPropertyChanged[] sources;
            INotifyCollectionChanged[] collections;
            lock (_lock)
            {
                // An in-progress attachment owns its cleanup if a custom event accessor disposes the view.
                sources = _dependents.Keys.Where(source => !ReferenceEquals(source, _attachingProperty)).ToArray();
                collections = _collections.Where(source => !ReferenceEquals(source, _attachingCollection)).ToArray();
                _dependents.Clear();
                _collections.Clear();
                _pending.Clear();
            }

            Array.Clear(_bindingDependencies, 0, _bindingDependencies.Length);
            _successfulStructuralDependencies.Clear();
            _successfulCollections.Clear();
            ClearRetry();
            foreach (var source in sources)
                Detach(source);
            foreach (var collection in collections)
                DetachCollection(collection);
        }

        private void WatchCollection(INotifyCollectionChanged source)
        {
            if (_instance is null)
                return;

            lock (_lock)
            {
                if (!_collections.Add(source))
                    return;
            }

            _attachingCollection = source;
            try
            {
                source.CollectionChanged += OnCollectionChanged;
            }
            catch
            {
                lock (_lock)
                {
                    _collections.Remove(source);
                }

                DetachCollection(source);
                throw;
            }
            finally
            {
                _attachingCollection = null;
            }

            if (_instance is null)
                DetachCollection(source);
        }

        private void UpdateCollections(HashSet<INotifyCollectionChanged> observed, bool succeeded)
        {
            if (succeeded)
            {
                _successfulCollections.Clear();
                _successfulCollections.UnionWith(observed);
            }
            else
            {
                observed.UnionWith(_successfulCollections);
            }

            INotifyCollectionChanged[] obsolete;
            lock (_lock)
            {
                obsolete = _collections.Where(source => !observed.Contains(source)).ToArray();
                _collections.ExceptWith(obsolete);
            }

            foreach (var source in obsolete)
                DetachCollection(source);
        }

        private void DetachCollection(INotifyCollectionChanged source)
        {
            try
            {
                source.CollectionChanged -= OnCollectionChanged;
            }
            catch (Exception error)
            {
                Logger.Error($"SLML could not detach a collection listener. {error}");
            }
        }

        private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs args)
        {
            if (sender is not INotifyCollectionChanged source)
                return;

            lock (_lock)
            {
                if (_collections.Contains(source))
                    _pending.Add(0);
            }
        }

        private void WatchBeforeReading(INotifyPropertyChanged source, string propertyName, int index)
        {
            if (_instance is null)
                return;

            bool attach;
            lock (_lock)
            {
                attach = !_dependents.TryGetValue(source, out var properties);
                if (properties is null)
                {
                    properties = new Dictionary<string, HashSet<int>>(StringComparer.Ordinal);
                    _dependents.Add(source, properties);
                }

                if (!properties.TryGetValue(propertyName, out var targets))
                {
                    targets = new HashSet<int>();
                    properties.Add(propertyName, targets);
                }

                targets.Add(index);
            }

            // Attach before reading the property so a concurrent change is queued for a subsequent refresh.
            if (!attach)
                return;

            _attachingProperty = source;
            try
            {
                source.PropertyChanged += OnPropertyChanged;
            }
            catch
            {
                lock (_lock)
                {
                    _dependents.Remove(source);
                }

                Detach(source);
                throw;
            }
            finally
            {
                _attachingProperty = null;
            }

            if (_instance is null)
                Detach(source);
        }

        private void UpdateDependencies(int index, Dictionary<INotifyPropertyChanged, HashSet<string>> observed)
        {
            if (_instance is null)
                return;

            var previous = _bindingDependencies[index];
            _bindingDependencies[index] = observed;

            if (previous is null)
                return;

            foreach (var entry in previous)
            {
                observed.TryGetValue(entry.Key, out var currentNames);
                bool detach = false;

                lock (_lock)
                {
                    if (!_dependents.TryGetValue(entry.Key, out var properties))
                        continue;

                    foreach (var name in entry.Value)
                    {
                        if (currentNames?.Contains(name) == true || !properties.TryGetValue(name, out var targets))
                            continue;

                        targets.Remove(index);
                        if (targets.Count == 0)
                            properties.Remove(name);
                    }

                    detach = properties.Count == 0 && _dependents.Remove(entry.Key);
                }

                if (detach)
                    Detach(entry.Key);
            }
        }

        private void Detach(INotifyPropertyChanged source)
        {
            try
            {
                source.PropertyChanged -= OnPropertyChanged;
            }
            catch (Exception error)
            {
                Logger.Error($"SLML could not detach a binding listener. {error}");
            }
        }

        private void OnPropertyChanged(object? sender, PropertyChangedEventArgs args)
        {
            if (sender is not INotifyPropertyChanged source)
                return;

            lock (_lock)
            {
                if (!_dependents.TryGetValue(source, out var properties))
                    return;

                if (string.IsNullOrEmpty(args.PropertyName))
                {
                    foreach (var targets in properties.Values)
                        _pending.UnionWith(targets);
                }
                else if (properties.TryGetValue(args.PropertyName, out var targets))
                {
                    _pending.UnionWith(targets);
                }
            }
        }

        private void OnUpdate()
        {
            if (_instance is not { } instance)
                return;

            int[] indexes;

            lock (_lock)
            {
                if (_pending.Count == 0)
                    return;

                indexes = _pending.ToArray();
                _pending.Clear();
            }

            if (_retry.Length > 0)
                indexes = indexes.Union(_retry).ToArray();

            Array.Sort(indexes);

            try
            {
                instance.Refresh(indexes);
                ClearRetry();
            }
            catch (Exception error)
            {
                if (_instance is not null)
                    _retry = indexes;

                Logger.Error($"SLML automatic refresh failed. {error}");
            }
        }
    }
}
