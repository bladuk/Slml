using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Slml.Core.Resources;

internal sealed class SlmlResourceScope
{
    private const string AssemblyPrefix = "assembly:";
    private readonly SlmlResourceResolver? _fallback;
    private readonly Assembly? _fallbackAssembly;
    private readonly Dictionary<string, Assembly> _assemblies = new(StringComparer.Ordinal);
    private readonly Dictionary<Assembly, (string Alias, SlmlResourceResolver Resolve)> _readers = new();
    // Keeps the origin of each returned name so nested references stay inside the library.
    private readonly Dictionary<string, (Assembly Assembly, string ManifestName)> _origins = new(StringComparer.Ordinal);

    public SlmlResourceScope(SlmlResourceResolver? fallback, Assembly? fallbackAssembly, IReadOnlyDictionary<string, Assembly>? assemblies)
    {
        _fallback = fallback;
        _fallbackAssembly = fallbackAssembly;
        if (assemblies is null)
            return;

        foreach (var registration in assemblies)
        {
            var alias = registration.Key;
            var assembly = registration.Value;
            if (alias.Length == 0 || alias.Any(character => char.IsWhiteSpace(character) || character == ':') || assembly is null)
                throw new ArgumentException($"Invalid resource assembly registration for alias '{alias}'.", nameof(assemblies));

            _assemblies.Add(alias, assembly);
        }
    }

    public bool CanResolve(string source, string reference) =>
        _fallback is not null || reference.StartsWith(AssemblyPrefix, StringComparison.Ordinal) || _origins.ContainsKey(source);

    public Assembly? GetAssembly(string source) =>
        _origins.TryGetValue(source, out var origin) ? origin.Assembly : _fallbackAssembly;

    public (string ResourceName, Stream Stream) Resolve(string source, string reference)
    {
        if (reference.StartsWith(AssemblyPrefix, StringComparison.Ordinal))
        {
            var separator = reference.IndexOf(':', AssemblyPrefix.Length);
            if (separator <= AssemblyPrefix.Length || separator == reference.Length - 1)
                throw new ArgumentException("Expected assembly:<simple name or alias>:<exact manifest name>.", nameof(reference));

            var name = reference.Substring(AssemblyPrefix.Length, separator - AssemblyPrefix.Length);
            var assembly = GetOrLoadAssembly(name);
            if (!_readers.ContainsKey(assembly))
                _readers.Add(assembly, (name, SlmlResourceResolvers.ForAssembly(assembly)));

            return Open(assembly, string.Empty, SlmlResourceResolvers.ManifestPrefix + reference.Substring(separator + 1));
        }

        if (_origins.TryGetValue(source, out var origin))
            return Open(origin.Assembly, origin.ManifestName, reference);

        if (_fallback is null)
            throw new InvalidOperationException($"Resource '{reference}' requires a resource resolver.");

        return _fallback(source, reference);
    }

    private (string ResourceName, Stream Stream) Open(Assembly assembly, string source, string reference)
    {
        var reader = _readers[assembly];
        var (manifestName, stream) = reader.Resolve(source, reference);
        var resourceName = $"{AssemblyPrefix}{reader.Alias}:{manifestName}";
        _origins[resourceName] = (assembly, manifestName);
        return (resourceName, stream);
    }

    private Assembly GetOrLoadAssembly(string name)
    {
        if (_assemblies.TryGetValue(name, out var assembly))
            return assembly;

        if (name is "." or ".." || name.Any(character => !char.IsLetterOrDigit(character) && character is not ('.' or '_' or '-')))
            throw new ArgumentException($"'{name}' is not a simple assembly name or a registered alias.", nameof(name));

        var loaded = AppDomain.CurrentDomain.GetAssemblies()
            .Where(candidate => !candidate.IsDynamic && !candidate.ReflectionOnly
                && string.Equals(candidate.GetName().Name, name, StringComparison.OrdinalIgnoreCase))
            .Take(2)
            .ToArray();
        if (loaded.Length > 1)
            throw new InvalidOperationException($"Multiple loaded assemblies match '{name}'. Register the intended assembly in ResourceAssemblies.");
        if (loaded.Length == 1)
        {
            assembly = loaded[0];
        }
        else
        {
            try
            {
                assembly = Assembly.Load(new AssemblyName { Name = name });
            }
            catch (FileNotFoundException error)
            {
                throw new FileNotFoundException($"Could not locate assembly '{name}'. Make it available to the host or register it in ResourceAssemblies.", error);
            }

            if (!string.Equals(assembly.GetName().Name, name, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"The host resolved '{name}' to a different assembly '{assembly.FullName}'.");
        }

        _assemblies.Add(name, assembly);
        return assembly;
    }
}
