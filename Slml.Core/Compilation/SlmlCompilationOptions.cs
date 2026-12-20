using System;
using System.Collections.Generic;
using System.Reflection;

namespace Slml.Core.Compilation;

/// <summary>Additional resources and CLR type aliases for compiling a template.</summary>
public sealed class SlmlCompilationOptions
{
    /// <summary>Optional case-sensitive overrides for assembly:name:manifest-name resource references.</summary>
    public IReadOnlyDictionary<string, Assembly> ResourceAssemblies { get; set; } = new Dictionary<string, Assembly>();

    /// <summary>Case-sensitive fallback prop type aliases supplied by the consumer.</summary>
    public IReadOnlyDictionary<string, Type> ComponentPropTypes { get; set; } = new Dictionary<string, Type>();

    /// <summary>Ordered stylesheet overrides for the canvas document.</summary>
    public IReadOnlyList<string> StylesheetSources { get; set; } = Array.Empty<string>();

    /// <summary>Whether to load stylesheet declarations in the canvas document.</summary>
    public bool IncludeDeclaredStylesheets { get; set; } = true;
}
