using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using DisplayKit.Elements;
using DisplayKit.Interfaces;
using LabApi.Features.Console;
using Slml.Core.Binding;
using Slml.Core.Compilation;
using Slml.Core.Models;
using Slml.DisplayKit.Binding;
using Slml.DisplayKit.Rendering.Models;

namespace Slml.DisplayKit.Rendering;

internal sealed class StructuralRenderState : IDisposable
{
    private static readonly Stopwatch AnimationClock = Stopwatch.StartNew();
    private static readonly TimeSpan SampleInterval = TimeSpan.FromTicks((TimeSpan.TicksPerSecond + 29) / 30);

    private readonly SlmlBlueprint _blueprint;
    private readonly int? _connectionId;
    private readonly int[] _subtreeEnds;
    private readonly Func<TimeSpan> _getTime;
    private Dictionary<string, IReadOnlyList<IDisplayElement>> _elements = new(StringComparer.Ordinal);
    private IDisplayElement[] _nodes = Array.Empty<IDisplayElement>();
    private BlueprintInstanceKey[] _instanceKeys = Array.Empty<BlueprintInstanceKey>();
    private IReadOnlyList<BlueprintInstanceKey> _iterations = Array.Empty<BlueprintInstanceKey>();
    private Dictionary<BlueprintInstanceKey, object?[]> _values = new();
    private DisplayCanvas? _canvas;
    private ElementTransitions[] _animatedNodes = Array.Empty<ElementTransitions>();
    private CanvasStyleUpdates? _styleUpdates;
    private RenderDraft? _pending;
    private TimeSpan? _lastSample;
    private bool _watchingAnimations;
    private bool _disposed;

    public StructuralRenderState(SlmlBlueprint blueprint, int? connectionId, Func<TimeSpan>? getTime = null)
    {
        _blueprint = blueprint;
        _connectionId = connectionId;
        _getTime = getTime ?? (() => AnimationClock.Elapsed);
        _subtreeEnds = new int[blueprint.Nodes.Count];

        for (var index = _subtreeEnds.Length - 1; index >= 0; index--)
        {
            _subtreeEnds[index] = Math.Max(_subtreeEnds[index], index + 1);
            var parent = blueprint.Nodes[index].ParentIndex;

            if (parent >= 0)
                _subtreeEnds[parent] = Math.Max(_subtreeEnds[parent], _subtreeEnds[index]);
        }
    }

    internal bool HasCanvas => _canvas is not null;

    public IReadOnlyList<IDisplayElement> FindElements(string id) =>
        _elements.TryGetValue(id, out var elements) ? elements : Array.Empty<IDisplayElement>();

    public void Refresh(BindingContext context, Action<INotifyPropertyChanged, string>? observe,
        Action<INotifyCollectionChanged>? observeCollection = null)
    {
        var iterations = new List<BlueprintInstanceKey>();
        var draft = Expand(context, observe, observeCollection, iterations);

        if (_disposed)
            return;

        var keys = draft.Select(node => node.Key).ToArray();
        var sameStructure = _instanceKeys.SequenceEqual(keys) && _iterations.SequenceEqual(iterations);
        var assignments = new List<(int NodeIndex, PropertyApplicator Property, object? Value)>();
        var values = new Dictionary<BlueprintInstanceKey, object?[]>(keys.Length);

        for (var index = 0; index < draft.Count && !_disposed; index++)
        {
            var (key, _, scope) = draft[index];
            var styles = _blueprint.Nodes[key.BlueprintIndex].Styles;

            if (styles.Count == 0)
                continue;

            var converted = new object?[styles.Count];
            _values.TryGetValue(key, out var previous);

            for (var styleIndex = 0; styleIndex < styles.Count && !_disposed; styleIndex++)
            {
                var style = styles[styleIndex];
                var property = PropertyApplicator.For(style.Name);
                var value = DisplayKitBindingTarget.Evaluate(style, property, scope, observe);

                if (!property.CanApply(value) && previous is not null)
                    value = previous[styleIndex];

                converted[styleIndex] = value;

                if (!_blueprint.HasTransitions && property.CanApply(value) &&
                    (!sameStructure || style.IsBound && !Equals(previous?[styleIndex], value)))
                {
                    assignments.Add((index, property, value));   
                }
            }

            values.Add(key, converted);
        }

        if (_disposed)
            return;

        if (_blueprint.HasTransitions)
        {
            RefreshTransitions(new RenderDraft(keys, draft.Select(node => node.ParentIndex).ToArray(), iterations, values, sameStructure), _getTime());
            return;
        }

        if (sameStructure)
        {
            ApplyAssignments(_nodes, assignments);
        }
        else
        {
            ReplaceCanvas(keys, draft.Select(node => node.ParentIndex).ToArray(), assignments);
        }

        if (!_disposed)
        {
            _instanceKeys = keys;
            _iterations = iterations;
            _values = values;
        }
    }

    private List<(BlueprintInstanceKey Key, int ParentIndex, BindingContext Context)> Expand(BindingContext context,
        Action<INotifyPropertyChanged, string>? observe,
        Action<INotifyCollectionChanged>? observeCollection,
        List<BlueprintInstanceKey> iterations)
    {
        var draft = new List<(BlueprintInstanceKey Key, int ParentIndex, BindingContext Context)>();
        var snapshots = new Dictionary<IEnumerable, object?[]>(ReferenceComparer<IEnumerable>.Instance);

        if (_blueprint.Nodes[0].Condition?.Evaluate(context, observe) != false && !_disposed)
            AddNode(new BlueprintInstanceKey(0, null), -1, context);

        return draft;

        void AddNode(BlueprintInstanceKey key, int parentIndex, BindingContext scope)
        {
            var node = _blueprint.Nodes[key.BlueprintIndex];
            
            if (node.Component is { } component)
                scope = component.CreateContext(scope, observe);

            if (_disposed)
                return;

            var index = parentIndex;

            if (node.Type is not (SlmlElementType.Component or SlmlElementType.Slot))
            {
                index = draft.Count;
                draft.Add((key, parentIndex, scope));
            }

            var matchedChain = -1;

            for (var childIndex = key.BlueprintIndex + 1; childIndex < _subtreeEnds[key.BlueprintIndex] && !_disposed; childIndex = _subtreeEnds[childIndex])
            {
                var child = _blueprint.Nodes[childIndex];

                if (child.Loop is { } loop)
                {
                    var items = Snapshot(loop, scope, observe, observeCollection, snapshots);
                    var occurrences = _blueprint.HasTransitions ? new Dictionary<ItemIdentity, int>() : null;

                    for (var itemIndex = 0; itemIndex < items.Length && !_disposed; itemIndex++)
                    {
                        var item = items[itemIndex];
                        IterationPath? animationPath = null;

                        if (occurrences is not null)
                        {
                            var identity = new ItemIdentity(item);

                            occurrences.TryGetValue(identity, out var occurrence);
                            occurrences[identity] = occurrence + 1;
                            animationPath = new IterationPath(key.Path?.AnimationPath, occurrence, item,
                                loopSite: childIndex);
                        }

                        var childKey = new BlueprintInstanceKey(childIndex, new IterationPath(key.Path, itemIndex, item, animationPath));
                        var iteration = scope.WithIteration(loop, item, itemIndex);
                        iterations.Add(childKey);

                        if (child.Condition?.Evaluate(iteration, observe) != false && !_disposed)
                            AddNode(childKey, index, iteration);
                    }

                    continue;
                }

                if (child.Condition is { } condition)
                {
                    if (matchedChain == condition.ChainStartIndex || !condition.Evaluate(scope, observe) || _disposed)
                        continue;

                    matchedChain = condition.ChainStartIndex;
                }

                AddNode(new BlueprintInstanceKey(childIndex, key.Path), index, scope);
            }
        }
    }

    private void RefreshTransitions(RenderDraft draft, TimeSpan now)
    {
        try
        {
            if (draft.SameStructure)
            {
                if (_pending is not null)
                {
                    _pending = null;

                    foreach (var node in _animatedNodes)
                        node.CancelExit(now);

                    _elements = BuildLookup(_instanceKeys, _animatedNodes);
                }

                CommitTransitions(draft, now);
                return;
            }

            var remaining = new HashSet<BlueprintInstanceKey>(draft.Keys.Select(key => key.ForAnimation()));

            for (var index = 0; index < _instanceKeys.Length; index++)
            {
                if (remaining.Contains(_instanceKeys[index].ForAnimation()))
                    _animatedNodes[index].CancelExit(now);
                else
                    _animatedNodes[index].Exit(now);
            }

            if (_animatedNodes.Any(node => node.IsFadingOut))
            {
                _pending = draft;
                _elements = BuildLookup(_instanceKeys, _animatedNodes, remaining);
            }
            else
            {
                _pending = null;
                CommitTransitions(draft, now);
            }
        }
        finally
        {
            UpdateAnimationSubscription();
        }
    }

    private void CommitTransitions(RenderDraft draft, TimeSpan now)
    {
        try
        {
            if (draft.SameStructure)
            {
                for (var index = 0; index < draft.Keys.Length; index++)
                {
                    draft.Values.TryGetValue(draft.Keys[index], out var values);
                    _animatedNodes[index].SetStyles(values, now);
                }

                ApplyAnimatedStyles();
            }
            else
            {
                ReplaceAnimatedCanvas(draft, now);
            }

            if (!_disposed)
            {
                _instanceKeys = draft.Keys;
                _iterations = draft.Iterations;
                _values = draft.Values;
            }
        }
        catch
        {
            RestoreExits();
            throw;
        }
    }

    private void ReplaceAnimatedCanvas(RenderDraft draft, TimeSpan now)
    {
        CanvasStyleUpdates? updates = null;
        DisplayCanvas? replacement;
        Dictionary<string, IReadOnlyList<IDisplayElement>> lookup;
        ElementTransitions[] animations = new ElementTransitions[draft.Keys.Length];

        try
        {
            replacement = CreateCanvas(draft.Keys, draft.Parents, (canvas, nodes) =>
            {
                var previous = new Dictionary<BlueprintInstanceKey, ElementTransitions>(_instanceKeys.Length);

                for (var index = 0; index < _instanceKeys.Length; index++)
                    previous.Add(_instanceKeys[index].ForAnimation(), _animatedNodes[index]);

                updates = new CanvasStyleUpdates(canvas);

                for (var index = 0; index < nodes.Length; index++)
                {
                    var key = draft.Keys[index];
                    var node = _blueprint.Nodes[key.BlueprintIndex];
                    previous.TryGetValue(key.ForAnimation(), out var oldNode);

                    var transition = new ElementTransitions(node, nodes[index], oldNode);
                    draft.Values.TryGetValue(key, out var values);
                    transition.SetStyles(values, now);

                    if (oldNode is null)
                        transition.Enter(now);

                    transition.Apply(updates);
                    animations[index] = transition;
                }
            }, out _, out lookup);
        }
        catch
        {
            updates?.Dispose();
            throw;
        }

        if (_disposed)
        {
            updates?.Dispose();
            return;
        }

        var previousCanvas = _canvas;

        _styleUpdates?.Dispose();
        _canvas = replacement;
        _styleUpdates = updates;
        _animatedNodes = animations;
        _elements = lookup;

        RetireCanvas(previousCanvas);
    }

    private Dictionary<string, IReadOnlyList<IDisplayElement>> BuildLookup(BlueprintInstanceKey[] keys,
        ElementTransitions[] nodes, HashSet<BlueprintInstanceKey>? remaining = null)
    {
        var ids = new Dictionary<string, List<IDisplayElement>>(StringComparer.Ordinal);

        for (var index = 0; index < keys.Length; index++)
        {
            var key = keys[index];
            if (_blueprint.Nodes[key.BlueprintIndex].Id is not { } id || remaining?.Contains(key.ForAnimation()) == false)
                continue;

            AddId(ids, id, nodes[index].Element);
        }

        return FreezeLookup(ids);
    }

    private void ApplyAnimatedStyles()
    {
        if (_styleUpdates is not { } updates)
            return;

        foreach (var node in _animatedNodes)
            node.Apply(updates);
    }

    private void RestoreExits()
    {
        if (_disposed)
            return;

        _elements = BuildLookup(_instanceKeys, _animatedNodes);

        foreach (var node in _animatedNodes)
            node.RestoreExit();

        ApplyAnimatedStyles();
    }

    private void UpdateAnimationSubscription()
    {
        var shouldWatch = !_disposed && (_pending is not null || _animatedNodes.Any(node => node.HasAnimations));

        if (_watchingAnimations == shouldWatch)
            return;

        _watchingAnimations = shouldWatch;

        if (shouldWatch)
            StaticUnityMethods.OnUpdate += OnAnimationUpdate;
        else
            StaticUnityMethods.OnUpdate -= OnAnimationUpdate;
    }

    private void OnAnimationUpdate()
    {
        if (!_watchingAnimations || _disposed)
            return;

        var now = _getTime();

        if (_lastSample is { } previous && now - previous < SampleInterval)
            return;

        _lastSample = now;

        try
        {
            foreach (var node in _animatedNodes)
                node.Advance(now);

            ApplyAnimatedStyles();

            if (_pending is { } draft && !_animatedNodes.Any(node => node.IsFadingOut))
            {
                _pending = null;

                try
                {
                    CommitTransitions(draft, now);
                }
                catch (Exception error)
                {
                    Logger.Error($"SLML could not replace a canvas after an exit transition. {error}");
                }
            }
        }
        catch (Exception error)
        {
            Logger.Error($"SLML could not advance a transition. {error}");
            _pending = null;

            foreach (var node in _animatedNodes)
                node.StopAnimations();

            try
            {
                RestoreExits();
            }
            catch (Exception restoreError)
            {
                Logger.Error($"SLML could not restore styles after a transition failed. {restoreError}");
            }
        }
        finally
        {
            UpdateAnimationSubscription();
        }
    }

    private object?[] Snapshot(SlmlLoop loop, BindingContext context, Action<INotifyPropertyChanged, string>? observe,
        Action<INotifyCollectionChanged>? observeCollection, Dictionary<IEnumerable, object?[]> snapshots)
    {
        try
        {
            var value = loop.Source.Resolve(context, observe);

            if (_disposed || value is null)
                return Array.Empty<object?>();

            if (value is not IEnumerable source || value is string)
                throw new FormatException("Expected a synchronous IEnumerable other than string.");

            if (snapshots.TryGetValue(source, out var snapshot))
                return snapshot;

            if (source is INotifyCollectionChanged notifying)
                observeCollection?.Invoke(notifying);

            if (_disposed)
                return Array.Empty<object?>();

            var items = new List<object?>();
            foreach (var item in source)
            {
                if (_disposed)
                    return Array.Empty<object?>();

                items.Add(item);
            }

            snapshot = items.ToArray();
            snapshots.Add(source, snapshot);

            return snapshot;
        }
        catch (Exception error)
        {
            var cause = error is TargetInvocationException { InnerException: { } inner } ? inner : error;
            throw new InvalidOperationException($"{loop.Location} Collection '{loop.Source.Path}' failed. {cause.Message}", cause);
        }
    }

    private void ReplaceCanvas(BlueprintInstanceKey[] keys, int[] parents,
        List<(int NodeIndex, PropertyApplicator Property, object? Value)> assignments)
    {
        var replacement = CreateCanvas(keys, parents, (_, nodes) => ApplyAssignments(nodes, assignments), out var elements, out var lookup);

        if (_disposed)
            return;

        var previousCanvas = _canvas;
        _canvas = replacement;
        _nodes = elements;
        _elements = lookup;

        RetireCanvas(previousCanvas);
    }

    private DisplayCanvas? CreateCanvas(BlueprintInstanceKey[] keys, int[] parents, Action<DisplayCanvas, IDisplayElement[]> prepare,
        out IDisplayElement[] nodes, out Dictionary<string, IReadOnlyList<IDisplayElement>> lookup)
    {
        DisplayCanvas? replacement = null;
        nodes = new IDisplayElement[keys.Length];

        try
        {
            var ids = new Dictionary<string, List<IDisplayElement>>(StringComparer.Ordinal);

            if (keys.Length > 0)
            {
                replacement = DisplayCanvas.Create();

                for (var index = 0; index < keys.Length && !_disposed; index++)
                {
                    var node = _blueprint.Nodes[keys[index].BlueprintIndex];
                    var element = index == 0 ? replacement : ElementFactory.CreateChild(node.Type, (DisplayElement)nodes[parents[index]]);

                    nodes[index] = element;

                    if (node.Id is not { } id)
                        continue;

                    AddId(ids, id, element);
                }

                if (!_disposed)
                    prepare(replacement, nodes);

                if (!_disposed)
                    SpawnCanvas(replacement);
            }

            lookup = FreezeLookup(ids);
        }
        catch (Exception error)
        {
            try
            {
                replacement?.Destroy();
            }
            catch (Exception cleanupError)
            {
                throw new AggregateException("SLML canvas creation and cleanup both failed.", error, cleanupError);
            }

            throw;
        }

        if (!_disposed)
            return replacement;

        replacement?.Destroy();
        return null;
    }

    private void SpawnCanvas(DisplayCanvas canvas)
    {
        if (_connectionId is { } recipient)
            canvas.Spawn(recipient);
        else
            canvas.Spawn();
    }

    private static void AddId(Dictionary<string, List<IDisplayElement>> ids, string id, IDisplayElement element)
    {
        if (!ids.TryGetValue(id, out var matches))
        {
            matches = new List<IDisplayElement>();
            ids.Add(id, matches);
        }

        matches.Add(element);
    }

    private static Dictionary<string, IReadOnlyList<IDisplayElement>> FreezeLookup(Dictionary<string, List<IDisplayElement>> ids) =>
        ids.ToDictionary(entry => entry.Key, entry => (IReadOnlyList<IDisplayElement>)entry.Value.AsReadOnly(), StringComparer.Ordinal);

    private static void RetireCanvas(DisplayCanvas? previousCanvas)
    {
        try
        {
            previousCanvas?.Destroy();
        }
        catch (Exception error)
        {
            Logger.Error($"SLML could not retire a replaced canvas. {error}");
        }
    }

    private void ApplyAssignments(IDisplayElement[] nodes, List<(int NodeIndex, PropertyApplicator Property, object? Value)> assignments)
    {
        foreach (var assignment in assignments)
        {
            if (_disposed)
                return;

            assignment.Property.Apply(nodes[assignment.NodeIndex], assignment.Value);
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _pending = null;

        UpdateAnimationSubscription();

        _styleUpdates?.Dispose();
        _styleUpdates = null;
        _animatedNodes = Array.Empty<ElementTransitions>();

        var canvas = _canvas;
        _canvas = null;
        _nodes = Array.Empty<IDisplayElement>();
        _instanceKeys = Array.Empty<BlueprintInstanceKey>();
        _iterations = Array.Empty<BlueprintInstanceKey>();
        _values.Clear();
        _elements.Clear();
        canvas?.Destroy();
    }
}