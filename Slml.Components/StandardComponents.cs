using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Slml.Core.Compilation;

namespace Slml.Components;

/// <summary>Provides explicit registration for consumers that use assembly or prop aliases in their options.</summary>
public static class StandardComponents
{
    /// <summary>Adds explicit stock registrations. Assembly imports discover the stock resources and types automatically.</summary>
    public static SlmlCompilationOptions Register(SlmlCompilationOptions? options = null)
    {
        options ??= new SlmlCompilationOptions();
        var assemblies = options.ResourceAssemblies.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        var types = options.ComponentPropTypes.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

        var assembly = typeof(StandardComponents).Assembly;
        AddAlias(assemblies, "Slml.Components", assembly);
        foreach (var attribute in assembly.GetCustomAttributes<SlmlPropTypeAliasAttribute>())
            AddAlias(types, attribute.Alias, attribute.Type);

        options.ResourceAssemblies = assemblies;
        options.ComponentPropTypes = types;
        return options;
    }

    private static void AddAlias<T>(Dictionary<string, T> aliases, string name, T value)
    {
        if (aliases.TryGetValue(name, out var existing) && !EqualityComparer<T>.Default.Equals(existing, value))
            throw new ArgumentException($"Alias '{name}' is already registered with a different value.");

        aliases[name] = value;
    }
}
