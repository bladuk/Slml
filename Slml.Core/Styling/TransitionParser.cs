using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Slml.Core.Models;

namespace Slml.Core.Styling;

internal static class TransitionParser
{
    public static bool IsDeclaration(string name) => name is "Transition" or "Transition.Enter" or "Transition.Exit";

    public static IReadOnlyList<SlmlTransition> ReadProperties(string value)
    {
        if (value.Trim() == "none")
            return Array.Empty<SlmlTransition>();

        var rules = new List<SlmlTransition>();
        foreach (var entry in value.Split(','))
        {
            var tokens = Tokens(entry);
            if (tokens.Length is < 2 or > 3)
                throw new FormatException("Expected a property, a duration, and optional easing in each transition.");

            var property = tokens[0];
            var timing = ReadTiming(tokens, 1);
            if (property == "all")
            {
                rules.Add(new SlmlTransition(property, timing));
                continue;
            }

            if (!SlssPropertyRegistry.TryGet(property, out var definition) || !definition.Fields.All(StyleParser.IsInterpolable))
                throw new FormatException($"'{property}' must name an interpolable stylesheet property.");

            foreach (var field in definition.Fields)
                rules.Add(new SlmlTransition(field, timing));
        }

        return rules.AsReadOnly();
    }

    public static SlmlTransitionTiming? ReadFade(string value)
    {
        if (value.Trim() == "none")
            return null;

        var tokens = Tokens(value);
        if (tokens.Length is < 1 or > 2)
            throw new FormatException("Expected a duration and optional easing.");

        return ReadTiming(tokens, 0);
    }

    private static string[] Tokens(string value) => value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    private static SlmlTransitionTiming ReadTiming(string[] tokens, int index)
    {
        var duration = tokens[index];
        var milliseconds = duration.EndsWith("ms", StringComparison.Ordinal);
        if (!duration.EndsWith("s", StringComparison.Ordinal)
            || !decimal.TryParse(duration.Substring(0, duration.Length - (milliseconds ? 2 : 1)), NumberStyles.Float,
                CultureInfo.InvariantCulture, out var amount)
            || amount < 0)
            throw new FormatException("Expected a finite, nonnegative duration in ms or s.");

        var ticksPerUnit = milliseconds ? TimeSpan.TicksPerMillisecond : TimeSpan.TicksPerSecond;
        if (amount > (decimal)long.MaxValue / ticksPerUnit)
            throw new FormatException("Transition duration is too large.");

        var easing = index + 1 == tokens.Length ? SlmlEasing.Ease : tokens[index + 1] switch
        {
            "linear" => SlmlEasing.Linear,
            "ease" => SlmlEasing.Ease,
            "ease-in" => SlmlEasing.EaseIn,
            "ease-out" => SlmlEasing.EaseOut,
            "ease-in-out" => SlmlEasing.EaseInOut,
            _ => throw new FormatException("Expected linear, ease, ease-in, ease-out, or ease-in-out."),
        };

        return new SlmlTransitionTiming(TimeSpan.FromTicks((long)(amount * ticksPerUnit)), easing);
    }
}
