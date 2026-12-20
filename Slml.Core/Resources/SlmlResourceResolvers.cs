using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Slml.Core.Resources;

/// <summary>Creates resolvers for embedded SLML resources.</summary>
public static class SlmlResourceResolvers
{
    internal const string ManifestPrefix = "manifest:";

    /// <summary>Resolves slash-separated relative paths and exact manifest names within one assembly.</summary>
    public static SlmlResourceResolver ForAssembly(Assembly assembly)
    {
        if (assembly is null)
            throw new ArgumentNullException(nameof(assembly));

        var names = new Lazy<ILookup<string, string>>(() =>
            assembly.GetManifestResourceNames().ToLookup(name => name, StringComparer.Ordinal));

        return (referringResourceName, reference) =>
        {
            var name = reference.StartsWith(ManifestPrefix, StringComparison.Ordinal)
                ? reference.Substring(ManifestPrefix.Length)
                : ResolveRelativeName(referringResourceName, reference);

            var count = names.Value[name].Count();
            if (count == 0)
                throw new FileNotFoundException($"Reference '{reference}' resolved to manifest name '{name}', which was not found in '{assembly.GetName().Name}'.", name);
            if (count > 1)
                throw new InvalidOperationException($"Reference '{reference}' resolved to ambiguous manifest name '{name}' in '{assembly.GetName().Name}'.");

            var stream = assembly.GetManifestResourceStream(name)
                ?? throw new FileNotFoundException($"Reference '{reference}' resolved to manifest name '{name}', which could not be opened.", name);
            return (name, stream);
        };
    }

    private static string ResolveRelativeName(string referringResourceName, string reference)
    {
        var separator = referringResourceName.LastIndexOf('/');
        if (separator < 0)
            throw new ArgumentException($"Relative reference '{reference}' requires a slash-separated logical name. Use manifest: with the exact resource name when referring from '{referringResourceName}'.");

        var attemptedName = referringResourceName.Substring(0, separator + 1) + reference;
        var segments = new List<string>();
        foreach (var segment in attemptedName.Split('/'))
        {
            switch (segment)
            {
                case ".":
                    break;
                case ".." when segments.Count > 0:
                    segments.RemoveAt(segments.Count - 1);
                    break;
                case "..":
                case "":
                    throw InvalidReference();
                default:
                    if (segment.IndexOf('\\') >= 0)
                        throw InvalidReference();

                    segments.Add(segment);
                    break;
            }
        }

        if (segments.Count == 0 || reference == "." || reference == ".." || reference.EndsWith("/.", StringComparison.Ordinal)
            || reference.EndsWith("/..", StringComparison.Ordinal))
            throw InvalidReference();

        return string.Join("/", segments);

        ArgumentException InvalidReference() => new($"Invalid relative reference '{reference}' for attempted manifest name '{attemptedName}'. Use a '/'-separated path to a resource within the assembly.");
    }
}
