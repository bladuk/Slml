using System;
using System.Collections.Generic;
using DisplayKit.Elements;
using DisplayKit.Interfaces;
using Slml.Core.Binding;
using Slml.Core.Compilation;
using Slml.Core.Models;
using Slml.DisplayKit.Binding;
using Slml.DisplayKit.Runtime;

namespace Slml.DisplayKit.Rendering;

internal static class DisplayKitRenderer
{
    public static SlmlViewInstance Spawn(SlmlBlueprint blueprint, BindingContext context, int? connectionId, Func<TimeSpan>? getTime)
    {
        if (blueprint.HasConditions || blueprint.HasLoops || blueprint.HasComponents || blueprint.HasTransitions)
        {
            var state = new StructuralRenderState(blueprint, connectionId, getTime);
            
            try
            {
                state.Refresh(context, observe: null);
                return new SlmlViewInstance(state, context);
            }
            catch
            {
                state.Dispose();
                throw;
            }
        }

        var nodes = blueprint.Nodes;
        var assignments = new List<(int NodeIndex, SlmlStyle Style, PropertyApplicator Property, object? Value)>();

        for (var index = 0; index < nodes.Count; index++)
        {
            foreach (var style in nodes[index].Styles)
            {
                var property = PropertyApplicator.For(style.Name);
                var value = DisplayKitBindingTarget.Evaluate(style, property, context);
                assignments.Add((index, style, property, value));
            }
        }

        var canvas = DisplayCanvas.Create();

        try
        {
            var elements = new IDisplayElement[nodes.Count];
            var ids = new Dictionary<string, IDisplayElement>(StringComparer.Ordinal);
            elements[0] = canvas;

            for (var index = 0; index < nodes.Count; index++)
            {
                var node = nodes[index];

                if (index > 0)
                    elements[index] = ElementFactory.CreateChild(node.Type, (DisplayElement)elements[node.ParentIndex]);

                if (node.Id is { } id)
                    ids.Add(id, elements[index]);
            }

            var bindings = new List<DisplayKitBindingTarget>();

            foreach (var assignment in assignments)
            {
                var element = elements[assignment.NodeIndex];

                if (assignment.Property.CanApply(assignment.Value))
                    assignment.Property.Apply(element, assignment.Value);

                if (assignment.Style.IsBound)
                    bindings.Add(new DisplayKitBindingTarget(element, assignment.Style, assignment.Property, assignment.Value));
            }

            var instance = new SlmlViewInstance(canvas, ids, bindings.ToArray(), context);

            if (connectionId is { } recipient)
                canvas.Spawn(recipient);
            else
                canvas.Spawn();

            return instance;
        }
        catch (Exception error)
        {
            try
            {
                canvas.Destroy();
            }
            catch (Exception cleanupError)
            {
                throw new AggregateException("SLML canvas creation and cleanup both failed.", error, cleanupError);
            }

            throw;
        }
    }
}
