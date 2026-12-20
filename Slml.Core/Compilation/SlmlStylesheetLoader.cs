using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;
using System.Xml.Linq;
using Slml.Core.Parsing;
using Slml.Core.Resources;
using Slml.Core.Styling;

namespace Slml.Core.Compilation;

internal static class SlmlStylesheetLoader
{
    public const string ElementName = "Stylesheet";

    public static SlssClassStyles Load(XElement root, string resourceName, SlmlResourceScope resources,
        IReadOnlyList<string>? stylesheetSources, bool includeDeclaredStylesheets)
    {
        var styles = new SlssClassStyles();
        foreach (var directive in root.Elements(ElementName))
        {
            var source = directive.Attribute("Source");
            if (source is null || string.IsNullOrWhiteSpace(source.Value) || directive.Attributes().Count() != 1
                || directive.Nodes().Any(node => node is not XComment && (node is not XText text || !string.IsNullOrWhiteSpace(text.Value))))
                throw SlmlValidator.Error(resourceName, directive, "Stylesheet requires one nonempty Source attribute and an empty body.");

            if (includeDeclaredStylesheets)
                Read(source.Value.Trim(), source);
        }

        if (stylesheetSources is not null)
        {
            foreach (var reference in stylesheetSources)
                Read(reference, source: null);
        }

        return styles;

        void Read(string reference, XAttribute? source)
        {
            if (string.IsNullOrWhiteSpace(reference))
                throw new ArgumentException("Stylesheet references must be nonempty.", nameof(stylesheetSources));

            if (!resources.CanResolve(resourceName, reference))
                throw Error(source, $"Stylesheet '{reference}' requires a resource resolver. Use the Compile overload that accepts one.");

            (string ResourceName, Stream Stream) resource;

            try
            {
                resource = resources.Resolve(resourceName, reference);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException
                or NotSupportedException or InvalidOperationException or SecurityException or BadImageFormatException)
            {
                throw Error(source, $"Could not open stylesheet '{reference}'. {error.Message}", error);
            }

            using var stream = resource.Stream;

            if (stream is null || !stream.CanRead || string.IsNullOrWhiteSpace(resource.ResourceName))
                throw Error(source, $"The resolver must return a name and a readable stream for stylesheet '{reference}'.");

            styles.Read(stream, resource.ResourceName);
        }

        SlmlParseException Error(XAttribute? source, string message, Exception? innerException = null) => source is null
            ? new SlmlParseException(resourceName, 0, 0, message, innerException)
            : SlmlValidator.Error(resourceName, source, message, innerException);
    }
}
