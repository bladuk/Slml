using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security;
using System.Xml;
using System.Xml.Linq;
using Slml.Core.Binding;
using Slml.Core.Models;
using Slml.Core.Parsing;
using Slml.Core.Resources;

namespace Slml.Core.Compilation;

internal sealed class SlmlComponentLoader
{
    private static readonly Dictionary<string, Type> BuiltInTypes = new(StringComparer.Ordinal)
    {
        ["bool"] = typeof(bool), ["byte"] = typeof(byte), ["sbyte"] = typeof(sbyte),
        ["short"] = typeof(short), ["ushort"] = typeof(ushort), ["int"] = typeof(int), ["uint"] = typeof(uint),
        ["long"] = typeof(long), ["ulong"] = typeof(ulong), ["float"] = typeof(float), ["double"] = typeof(double),
        ["decimal"] = typeof(decimal), ["char"] = typeof(char), ["string"] = typeof(string), ["object"] = typeof(object),
        ["nint"] = typeof(IntPtr), ["nuint"] = typeof(UIntPtr),
    };

    private readonly SlmlResourceScope _resources;
    private readonly Dictionary<(string Source, string Reference), string> _lookups = new();
    private readonly Dictionary<string, SlmlMarkupDocument> _definitions = new(StringComparer.Ordinal);
    private readonly List<string> _importPath = new();
    private readonly Dictionary<string, Type> _configuredTypes = new(StringComparer.Ordinal);
    private readonly Dictionary<Assembly, Dictionary<string, Type>> _assemblyTypes = new();

    public SlmlComponentLoader(SlmlResourceScope resources, IReadOnlyDictionary<string, Type>? types)
    {
        _resources = resources;
        if (types is null)
            return;

        foreach (var pair in types)
        {
            AddType(_configuredTypes, pair.Key, pair.Value);
        }
    }

    public IEnumerable<SlmlMarkupDocument> Definitions => _definitions.Values;

    public SlmlMarkupDocument LoadCanvas(XElement root, string source, IReadOnlyList<string>? stylesheetSources, bool includeDeclaredStylesheets)
    {
        SlmlValidator.ReadElementType(root, source, depth: 1);
        ValidateIds(root, source);
        var styles = SlmlStylesheetLoader.Load(root, source, _resources, stylesheetSources, includeDeclaredStylesheets);
        _importPath.Add(source);
        var imports = ReadImports(root, source);
        _importPath.RemoveAt(0);
        return new SlmlMarkupDocument(source, root, styles, imports, Array.Empty<SlmlComponentProp>(), hasSlot: false);
    }

    public static bool IsDeclaration(XName name) => name == "Component" || name == "Prop" || name == SlmlStylesheetLoader.ElementName;

    public static bool IsTrivia(XNode node) => node is XComment || node is XText text && string.IsNullOrWhiteSpace(text.Value);

    private IReadOnlyDictionary<string, SlmlMarkupDocument> ReadImports(XElement root, string source)
    {
        var imports = new Dictionary<string, SlmlMarkupDocument>(StringComparer.Ordinal);
        foreach (var import in root.Elements("Component"))
        {
            var name = import.Attribute("Name");
            var reference = import.Attribute("Source");
            if (name is null || reference is null || string.IsNullOrWhiteSpace(reference.Value)
                || import.Attributes().Count() != 2 || import.Nodes().Any(node => !IsTrivia(node)))
                throw SlmlValidator.Error(source, import, "A Component import requires Name, a nonempty Source, and an empty body.");

            try
            {
                XmlConvert.VerifyNCName(name.Value);
            }
            catch (XmlException error)
            {
                throw SlmlValidator.Error(source, name, "A component alias must be a nonempty XML name without a namespace prefix.", error);
            }

            if (name.Value is "Canvas" or "Element" or "Text" or "Component" or "Prop" or "Slot" or "Stylesheet"
                || imports.ContainsKey(name.Value))
                throw SlmlValidator.Error(source, name, $"Reserved or duplicate component alias '{name.Value}'.");

            imports.Add(name.Value, ReadImport(source, reference));
        }

        return imports;
    }

    private SlmlMarkupDocument ReadImport(string source, XAttribute reference)
    {
        var resource = reference.Value.Trim();
        if (!_resources.CanResolve(source, resource))
            throw SlmlValidator.Error(source, reference, $"Component '{resource}' requires a resource resolver.");

        if (_lookups.TryGetValue((source, resource), out var cachedName))
            return _definitions[cachedName];

        (string Name, Stream Stream) resolved;
        try
        {
            resolved = _resources.Resolve(source, resource);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException
            or NotSupportedException or InvalidOperationException or SecurityException or BadImageFormatException)
        {
            throw SlmlValidator.Error(source, reference, $"Could not open component '{resource}'. {error.Message}", error);
        }

        XElement definition;
        using (var stream = resolved.Stream)
        {
            if (stream is null || !stream.CanRead || string.IsNullOrWhiteSpace(resolved.Name))
                throw SlmlValidator.Error(source, reference, $"The resolver must return a name and a readable stream for component '{resource}'.");
            if (_importPath.Contains(resolved.Name))
                throw SlmlValidator.Error(source, reference, $"Component import cycle: {string.Join(" -> ", _importPath.Append(resolved.Name))}.");
            if (_definitions.TryGetValue(resolved.Name, out var cached))
            {
                _lookups.Add((source, resource), resolved.Name);
                return cached;
            }

            SlmlValidator.ValidateDepth(source, reference, _importPath.Count + 1);
            definition = SlmlParser.Parse(stream, resolved.Name, "Component");
        }

        _importPath.Add(resolved.Name);
        var document = ReadDefinition(definition, resolved.Name);
        _importPath.RemoveAt(_importPath.Count - 1);
        _definitions.Add(resolved.Name, document);
        _lookups.Add((source, resource), resolved.Name);
        return document;
    }

    private SlmlMarkupDocument ReadDefinition(XElement definition, string source)
    {
        if (definition.Name != "Component" || definition.HasAttributes)
            throw SlmlValidator.Error(source, definition, "A component resource requires a Component root without attributes.");

        XElement? root = null;
        foreach (var node in definition.Nodes())
        {
            if (IsTrivia(node) || node is XElement directive && IsDeclaration(directive.Name))
                continue;
            if (root is not null || node is not XElement element || (element.Name != "Element" && element.Name != "Text"))
                throw SlmlValidator.Error(source, node, "A component definition must have exactly one Element or Text root.");

            root = element;
        }

        if (root is null)
            throw SlmlValidator.Error(source, definition, "A component definition must have exactly one Element or Text root.");
        if (root.Attribute("sl-for") is { } loop)
            throw SlmlValidator.Error(source, loop, "Repeat the component invocation or a child inside the component root.");

        ValidateIds(root, source);
        var slots = root.Descendants("Slot").Take(2).ToArray();
        if (slots.Length > 1)
            throw SlmlValidator.Error(source, slots[1], "A component definition may contain only one Slot.");

        var props = ReadProps(definition, source);
        var styles = SlmlStylesheetLoader.Load(definition, source, _resources, stylesheetSources: null, includeDeclaredStylesheets: true);
        return new SlmlMarkupDocument(source, root, styles, ReadImports(definition, source), props, slots.Length == 1);
    }

    private SlmlComponentProp[] ReadProps(XElement root, string source)
    {
        var props = new Dictionary<string, SlmlComponentProp>(StringComparer.Ordinal);
        foreach (var element in root.Elements("Prop"))
        {
            var name = element.Attribute("Name");
            var type = element.Attribute("Type");
            var optional = element.Attribute("Optional");
            var fallback = element.Attribute("Default");
            if (name is null || type is null || element.Nodes().Any(node => !IsTrivia(node))
                || element.Attributes().Any(attribute => attribute != name && attribute != type && attribute != optional && attribute != fallback))
                throw SlmlValidator.Error(source, element, "Prop requires Name and Type and accepts Optional and Default attributes.");
            if (!BindingExpression.IsIdentifier(name.Value) || name.Value is "Id" or "Class" || props.ContainsKey(name.Value))
                throw SlmlValidator.Error(source, name, $"Invalid, reserved, or duplicate prop name '{name.Value}'.");

            var nullable = type.Value.EndsWith("?", StringComparison.Ordinal);
            var alias = nullable ? type.Value.Substring(0, type.Value.Length - 1) : type.Value;
            var target = ResolvePropType(source, type, alias);
            if (target is null || nullable && (!target.IsValueType || Nullable.GetUnderlyingType(target) is not null))
                throw SlmlValidator.Error(source, type, $"Unknown or invalid prop type alias '{type.Value}'.");
            if (nullable)
                target = typeof(Nullable<>).MakeGenericType(target);

            if (optional is not null && optional.Value is not ("true" or "false"))
                throw SlmlValidator.Error(source, optional, "Optional must be 'true' or 'false'.");

            var required = fallback is null && optional?.Value != "true";
            object? value = null;
            if (fallback is not null)
            {
                try
                {
                    value = SlmlComponentProp.ParseLiteral(target, fallback.Value);
                }
                catch (Exception error) when (error is FormatException or OverflowException)
                {
                    throw SlmlValidator.Error(source, fallback, $"Invalid default for prop '{name.Value}'. {error.Message}", error);
                }
            }
            else if (!required && target.IsValueType)
            {
                value = Array.CreateInstance(target, 1).GetValue(0);
            }

            props.Add(name.Value, new SlmlComponentProp(name.Value, target, required, value));
        }

        return props.Values.ToArray();
    }

    private Type? ResolvePropType(string source, XAttribute declaration, string alias)
    {
        if (BuiltInTypes.TryGetValue(alias, out var type))
            return type;
        if (_resources.GetAssembly(source) is { } assembly)
        {
            if (!_assemblyTypes.TryGetValue(assembly, out var localTypes))
            {
                localTypes = new Dictionary<string, Type>(StringComparer.Ordinal);
                try
                {
                    foreach (var attribute in assembly.GetCustomAttributes<SlmlPropTypeAliasAttribute>())
                        AddType(localTypes, attribute.Alias, attribute.Type);
                }
                catch (Exception error) when (error is ArgumentException or TypeLoadException or CustomAttributeFormatException
                    or IOException or BadImageFormatException)
                {
                    throw SlmlValidator.Error(source, declaration, $"Could not read prop aliases from '{assembly.GetName().Name}'. {error.Message}", error);
                }

                _assemblyTypes.Add(assembly, localTypes);
            }

            if (localTypes.TryGetValue(alias, out type))
                return type;
        }

        return _configuredTypes.TryGetValue(alias, out type) ? type : null;
    }

    private static void AddType(Dictionary<string, Type> types, string alias, Type type)
    {
        if (string.IsNullOrEmpty(alias) || !BindingExpression.IsIdentifier(alias) || BuiltInTypes.ContainsKey(alias) || types.ContainsKey(alias))
            throw new ArgumentException($"Invalid or duplicate component prop type alias '{alias}'.");
        if (type is null || type == typeof(void) || type.IsPointer || type.IsByRef || type.ContainsGenericParameters
            || type == typeof(ArgIterator) || type == typeof(RuntimeArgumentHandle) || type == typeof(TypedReference)
            || type.GetCustomAttributesData().Any(attribute => attribute.AttributeType.FullName == "System.Runtime.CompilerServices.IsByRefLikeAttribute"))
            throw new ArgumentException($"Alias '{alias}' must refer to a closed CLR type that can be boxed.");

        types.Add(alias, type);
    }

    private static void ValidateIds(XElement root, string source)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var element in root.DescendantsAndSelf())
            SlmlValidator.ReadId(element, source, ids);
    }
}
