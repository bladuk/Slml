using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Slml.Core.Binding;
using Slml.Core.Conditions;
using Slml.Core.Models;
using Slml.Core.Parsing;
using Slml.Core.Resources;
using Slml.Core.Styling;

namespace Slml.Core.Compilation;

public static class SlmlCompiler
{
    private const string IdentifierPattern = @"[\p{L}_][\p{L}\p{Nd}_]*";
    private static readonly Regex LoopPattern = new(
        $@"\A(?:\(\s*(?<item>{IdentifierPattern})\s*,\s*(?<index>{IdentifierPattern})\s*\)|(?<item>{IdentifierPattern}))\s+in\s+(?<path>.+)\z",
        RegexOptions.CultureInvariant);

    /// <summary>Reads, validates, and compiles a document. The caller owns the input stream.</summary>
    public static SlmlBlueprint Compile(Stream stream, string source = "SLML document") =>
        CompileDocument(stream, source, resolver: null, stylesheetSources: null, includeDeclaredStylesheets: true, propTypes: null);

    /// <summary>Compiles markup with resolved resources. The caller owns the markup stream.</summary>
    public static SlmlBlueprint Compile(Stream stream, string resourceName, SlmlResourceResolver resolver,
        IReadOnlyList<string>? stylesheetSources = null, bool includeDeclaredStylesheets = true)
    {
        if (string.IsNullOrWhiteSpace(resourceName))
            throw new ArgumentException("A markup resource name is required.", nameof(resourceName));
        if (resolver is null)
            throw new ArgumentNullException(nameof(resolver));

        return CompileDocument(stream, resourceName, resolver, stylesheetSources, includeDeclaredStylesheets, propTypes: null);
    }

    /// <summary>Compiles markup with resolver and component prop type aliases. The caller owns the markup stream.</summary>
    public static SlmlBlueprint Compile(SlmlCompilationOptions options, Stream stream, string resourceName, SlmlResourceResolver resolver)
    {
        if (options is null)
            throw new ArgumentNullException(nameof(options));

        if (string.IsNullOrWhiteSpace(resourceName))
            throw new ArgumentException("A markup resource name is required.", nameof(resourceName));

        if (resolver is null)
            throw new ArgumentNullException(nameof(resolver));

        return CompileWithOptions(options, stream, resourceName, resolver, resourceAssembly: null);
    }

    /// <summary>Compiles an embedded template and resolves its relative resources and local prop aliases.</summary>
    public static SlmlBlueprint CompileResource(Assembly assembly, string resourceName, SlmlCompilationOptions? options = null)
    {
        if (assembly is null)
            throw new ArgumentNullException(nameof(assembly));

        if (string.IsNullOrWhiteSpace(resourceName))
            throw new ArgumentException("An exact manifest resource name is required.", nameof(resourceName));

        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new FileNotFoundException($"SLML resource '{resourceName}' was not found in '{assembly.GetName().Name}'.", resourceName);

        return CompileWithOptions(options ?? new SlmlCompilationOptions(), stream, resourceName, SlmlResourceResolvers.ForAssembly(assembly), assembly);
    }

    private static SlmlBlueprint CompileWithOptions(SlmlCompilationOptions options, Stream stream, string resourceName,
        SlmlResourceResolver resolver, Assembly? resourceAssembly)
    {
        if (options.StylesheetSources is not { } stylesheets || options.ComponentPropTypes is not { } types)
            throw new ArgumentException("StylesheetSources and ComponentPropTypes must be nonnull.", nameof(options));

        if (options.ResourceAssemblies is not { } assemblies)
            throw new ArgumentException("ResourceAssemblies must be nonnull.", nameof(options));

        return CompileDocument(stream, resourceName, resolver, stylesheets.ToArray(), options.IncludeDeclaredStylesheets, types, assemblies, resourceAssembly);
    }

    private static SlmlBlueprint CompileDocument(Stream stream, string source, SlmlResourceResolver? resolver,
        IReadOnlyList<string>? stylesheetSources, bool includeDeclaredStylesheets, IReadOnlyDictionary<string, Type>? propTypes,
        IReadOnlyDictionary<string, Assembly>? assemblies = null, Assembly? resourceAssembly = null)
    {
        if (stream is null)
            throw new ArgumentNullException(nameof(stream));

        var root = SlmlParser.Parse(stream, source);
        var resources = new SlmlResourceScope(resolver, resourceAssembly, assemblies);
        var loader = new SlmlComponentLoader(resources, propTypes);
        var canvas = loader.LoadCanvas(root, source, stylesheetSources, includeDeclaredStylesheets);

        foreach (var definition in loader.Definitions)
        {
            // Validate even unused imports and fallbacks without expanding their dependencies again.
            var validation = new BlueprintBuilder(composed: true, validateOnly: true);
            var props = new SlmlComponent(definition.Props.Select(prop =>
                (prop, (BindingExpression?)null, prop.DefaultValue, definition.Source)).ToArray());

            validation.ReadNode(definition.Root, new MarkupScope(definition, component: props),
                parentIndex: -1, renderedParentIndex: -1, depth: 2, previousSiblingIndex: -1);
        }

        var builder = new BlueprintBuilder(composed: canvas.Imports.Count > 0);
        builder.ReadNode(root, new MarkupScope(canvas), parentIndex: -1, renderedParentIndex: -1, depth: 1, previousSiblingIndex: -1);
        return new SlmlBlueprint(builder.Nodes.ToArray());
    }

    private sealed class MarkupScope(SlmlMarkupDocument document, SlmlLoop? loop = null, SlmlComponent? component = null,
        string? idPrefix = null, SlotContent? content = null)
    {
        public SlmlMarkupDocument Document { get; } = document;

        public SlmlLoop? Loop { get; } = loop;

        public SlmlComponent? Component { get; } = component;

        public string? IdPrefix { get; } = idPrefix;

        public SlotContent? Content { get; } = content;

        public MarkupScope WithLoop(SlmlLoop? enclosingLoop) => enclosingLoop is null
            ? this : new MarkupScope(Document, enclosingLoop, Component, IdPrefix, Content);

        public string? QualifyId(string? id) => id is null || IdPrefix is null ? id : $"{IdPrefix}.{id}";
    }

    private sealed class SlotContent(XElement invocation, MarkupScope scope)
    {
        public XElement Invocation { get; } = invocation;
        public MarkupScope Scope { get; } = scope;
    }

    private sealed class BlueprintBuilder(bool composed, bool validateOnly = false)
    {
        private const int MaxComposedNodes = 100_000;

        public List<SlmlNode> Nodes { get; } = new();

        public void ReadNode(XElement element, MarkupScope scope, int parentIndex, int renderedParentIndex, int depth,
            int previousSiblingIndex, string? invocationId = null, List<SlmlStyle>? overrides = null)
        {
            var document = scope.Document;
            var source = document.Source;
            SlmlValidator.ValidateDepth(source, element, depth);
            if (composed && Nodes.Count >= MaxComposedNodes)
                throw SlmlValidator.Error(source, element, $"SLML supports up to {MaxComposedNodes} nodes in composed markup.");

            if (element.Name == "Slot" && scope.Component is not null)
            {
                if (element.HasAttributes)
                    throw SlmlValidator.Error(source, element, "Slot does not accept attributes.");

                var slotIndex = Nodes.Count;
                Nodes.Add(new SlmlNode(SlmlElementType.Slot, parentIndex, null, Array.Empty<SlmlStyle>(), null, null));
                ReadChildren(scope.Content?.Invocation ?? element, scope.Content?.Scope ?? scope, slotIndex, renderedParentIndex, depth + 1);
                return;
            }

            var isInvocation = document.Imports.TryGetValue(element.Name.ToString(), out var definition);
            var type = isInvocation ? SlmlElementType.Component : SlmlValidator.ReadElementType(element, source, depth);
            var id = scope.QualifyId(element.Attribute("Id")?.Value);
            var loop = ReadLoop(element, type, scope);
            scope = scope.WithLoop(loop);
            var condition = ReadCondition(element, type, source, Nodes, previousSiblingIndex, scope, hasLoop: loop is not null);
            if (definition is not null)
            {
                ReadInvocation(element, definition, scope, parentIndex, renderedParentIndex, depth, id, loop, condition);
                return;
            }

            var styles = ReadStyles(element, type, scope);
            if (type == SlmlElementType.Text && ReadTextContent(element, source) is { } content)
                styles.Add(content);

            var parent = renderedParentIndex >= 0 ? Nodes[renderedParentIndex] : null;
            ResolveCascade(styles, parent, element.Attribute("Class"), document.Styles, type, source,
                inherit: composed || document.Styles.HasStylesheets);
            if (overrides is not null)
                ApplyOverrides(styles, overrides);

            var nodeIndex = Nodes.Count;
            Nodes.Add(new SlmlNode(type, parentIndex, invocationId ?? id, styles.ToArray(), condition, loop));
            if (type != SlmlElementType.Text)
                ReadChildren(element, scope, nodeIndex, nodeIndex, depth + 1, isCanvas: type == SlmlElementType.Canvas);
        }

        private void ReadInvocation(XElement element, SlmlMarkupDocument definition, MarkupScope caller, int parentIndex,
            int renderedParentIndex, int depth, string? id, SlmlLoop? loop, SlmlCondition? condition)
        {
            var source = caller.Document.Source;
            var hasChildren = element.Nodes().Any(node => !SlmlComponentLoader.IsTrivia(node));
            if (hasChildren && !definition.HasSlot)
                throw SlmlValidator.Error(source, element, $"Component '{element.Name}' does not declare a Slot.");

            var props = new (SlmlComponentProp, BindingExpression?, object?, string)[definition.Props.Length];
            var propNames = new HashSet<string>(StringComparer.Ordinal);
            for (var index = 0; index < props.Length; index++)
            {
                var prop = definition.Props[index];
                propNames.Add(prop.Name);
                var attribute = element.Attribute(prop.Name);
                if (attribute is null)
                {
                    if (prop.Required)
                        throw SlmlValidator.Error(source, element, $"Component '{element.Name}' requires prop '{prop.Name}'.");
                    props[index] = (prop, null, prop.DefaultValue, source);
                    continue;
                }

                try
                {
                    if (attribute.Value.StartsWith("{", StringComparison.Ordinal) && !attribute.Value.StartsWith("{}", StringComparison.Ordinal))
                    {
                        var binding = BindingExpression.Parse(attribute.Value, allowFormat: false, caller.Loop, caller.Component);
                        props[index] = (prop, binding, null, AttributeLocation(source, attribute));
                    }
                    else
                    {
                        var literal = SlmlComponentProp.ParseLiteral(prop.Type, attribute.Value);
                        props[index] = (prop, null, literal, AttributeLocation(source, attribute));
                    }
                }
                catch (Exception error) when (error is FormatException or OverflowException)
                {
                    throw SlmlValidator.Error(source, attribute, $"Invalid prop '{prop.Name}'. {error.Message}", error);
                }
            }

            var rootType = SlmlValidator.ReadElementType(definition.Root, definition.Source, depth: 2);
            var overrides = ReadStyles(element, rootType, caller, propNames);
            ResolveCascade(overrides, null, element.Attribute("Class"), caller.Document.Styles, rootType, source, inherit: false);

            var component = new SlmlComponent(props);
            var indexOfInvocation = Nodes.Count;
            Nodes.Add(new SlmlNode(SlmlElementType.Component, parentIndex, null, Array.Empty<SlmlStyle>(), condition, loop, component));
            if (validateOnly)
            {
                ReadChildren(element, caller, indexOfInvocation, renderedParentIndex, depth + 1);
                return;
            }

            var content = hasChildren ? new SlotContent(element, caller) : null;
            var scope = new MarkupScope(definition, component: component, idPrefix: id ?? caller.IdPrefix, content: content);
            ReadNode(definition.Root, scope, indexOfInvocation, renderedParentIndex, depth + 1,
                previousSiblingIndex: -1, invocationId: id, overrides: overrides);
        }

        private void ReadChildren(XElement parent, MarkupScope scope, int parentIndex, int renderedParentIndex, int depth,
            bool isCanvas = false)
        {
            var previousChildIndex = -1;
            foreach (var child in parent.Nodes())
            {
                if (SlmlComponentLoader.IsTrivia(child))
                    continue;
                if (child is not XElement element)
                    throw SlmlValidator.Error(scope.Document.Source, child, $"Unexpected content inside '{parent.Name}'. Put text inside a Text element.");
                if (isCanvas && (element.Name == "Component" || element.Name == SlmlStylesheetLoader.ElementName))
                    continue;

                var childIndex = Nodes.Count;
                ReadNode(element, scope, parentIndex, renderedParentIndex, depth, previousChildIndex);
                previousChildIndex = childIndex;
            }
        }
    }

    private static List<SlmlStyle> ReadStyles(XElement element, SlmlElementType type, MarkupScope scope, HashSet<string>? propNames = null)
    {
        var styles = new List<SlmlStyle>();
        foreach (var attribute in element.Attributes())
        {
            var name = attribute.Name.ToString();
            if (name is "Id" or "Class" or "sl-for" || IsCondition(name) || propNames?.Contains(name) == true)
                continue;
            if (propNames is not null && !StyleParser.IsKnown(name))
                throw SlmlValidator.Error(scope.Document.Source, attribute, $"Unknown prop or root style '{name}' on '{element.Name}'.");

            styles.Add(ReadStyle(element, attribute, type, scope));
        }

        return styles;
    }

    private static bool IsCondition(string name) => name is "sl-if" or "sl-if-else" or "sl-else";

    private static SlmlLoop? ReadLoop(XElement element, SlmlElementType type, MarkupScope scope)
    {
        var source = scope.Document.Source;
        if (element.Attribute("sl-for") is not { } directive)
            return null;
        if (type == SlmlElementType.Canvas)
            throw SlmlValidator.Error(source, directive, "Canvas does not support sl-for.");

        try
        {
            var match = LoopPattern.Match(directive.Value.Trim());
            if (!match.Success)
                throw new FormatException("Expected 'item in path' or '(item, index) in path'.");

            var itemAlias = match.Groups["item"].Value;
            var indexAlias = match.Groups["index"].Success ? match.Groups["index"].Value : null;
            if (itemAlias == indexAlias)
                throw new FormatException("The item and index must have distinct aliases.");
            if (IsReservedAlias(itemAlias) || IsReservedAlias(indexAlias))
                throw new FormatException("Global, Local, Player, Props, true, false, and null are reserved names.");

            var collection = BindingExpression.ParsePath(match.Groups["path"].Value, scope.Loop, component: scope.Component);
            return new SlmlLoop(itemAlias, indexAlias, collection, AttributeLocation(source, directive), scope.Loop);
        }
        catch (FormatException error)
        {
            throw SlmlValidator.Error(source, directive, $"Attribute 'sl-for'. {error.Message}", error);
        }
    }

    private static bool IsReservedAlias(string? alias) => alias is "Global" or "Local" or "Player" or "Props" or "true" or "false" or "null";

    private static SlmlCondition? ReadCondition(XElement element, SlmlElementType type, string source,
        List<SlmlNode> nodes, int previousSiblingIndex, MarkupScope scope, bool hasLoop)
    {
        XAttribute? directive = null;
        foreach (var attribute in element.Attributes())
        {
            if (!IsCondition(attribute.Name.ToString()))
                continue;
            if (directive is not null)
                throw SlmlValidator.Error(source, attribute, "Choose only one conditional directive per element.");

            directive = attribute;
        }

        if (directive is null)
            return null;

        var name = directive.Name.ToString();
        var kind = name switch
        {
            "sl-if" => SlmlConditionKind.If,
            "sl-if-else" => SlmlConditionKind.ElseIf,
            _ => SlmlConditionKind.Else,
        };
        var chainStartIndex = nodes.Count;
        if (kind != SlmlConditionKind.If)
        {
            if (type == SlmlElementType.Canvas)
                throw SlmlValidator.Error(source, directive, "Canvas supports only sl-if.");
            if (hasLoop || previousSiblingIndex >= 0 && nodes[previousSiblingIndex].Loop is not null)
                throw SlmlValidator.Error(source, directive, $"'{name}' cannot continue a conditional chain across sl-for siblings.");
            if (previousSiblingIndex < 0 || nodes[previousSiblingIndex].Condition is not { Kind: not SlmlConditionKind.Else } previous)
                throw SlmlValidator.Error(source, directive, $"'{name}' must immediately follow an sl-if or sl-if-else sibling.");

            chainStartIndex = previous.ChainStartIndex;
        }

        ConditionExpression? expression = null;
        if (kind == SlmlConditionKind.Else)
        {
            if (!string.IsNullOrWhiteSpace(directive.Value))
                throw SlmlValidator.Error(source, directive, "sl-else requires an empty value.");
        }
        else
        {
            try
            {
                expression = ConditionExpression.Parse(directive.Value, scope.Loop, scope.Component);
            }
            catch (FormatException error)
            {
                throw SlmlValidator.Error(source, directive, $"Attribute '{name}'. {error.Message}", error);
            }
        }

        return new SlmlCondition(kind, expression, chainStartIndex, AttributeLocation(source, directive));
    }

    private static void ResolveCascade(List<SlmlStyle> inline, SlmlNode? parent, XAttribute? classAttribute,
        SlssClassStyles classStyles, SlmlElementType type, string source, bool inherit)
    {
        if (!inherit && classAttribute is null)
            return;

        var winners = new Dictionary<string, SlmlStyle>(StringComparer.Ordinal);
        if (inherit && parent is not null)
        {
            foreach (var style in parent.Styles)
            {
                if (style.Name.StartsWith("Text.", StringComparison.Ordinal))
                    winners.Add(style.Name, style);
            }
        }

        if (classAttribute is not null)
        {
            var declarations = new Dictionary<string, (int Order, SlmlStyle Style)>(StringComparer.Ordinal);
            foreach (var className in classAttribute.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!SlssParser.IsIdentifier(className))
                    throw SlmlValidator.Error(source, classAttribute, $"Invalid class name '{className}'.");
                if (!classStyles.ApplyClass(className, declarations))
                    throw SlmlValidator.Error(source, classAttribute, $"Unknown class '{className}'.");
            }

            foreach (var declaration in declarations)
            {
                if (type == SlmlElementType.Canvas && declaration.Key == "Display.Display")
                    throw SlmlValidator.Error(source, classAttribute, $"Use DefaultVisibility on Canvas. {declaration.Value.Style.Location}");

                winners[declaration.Key] = declaration.Value.Style;
            }
        }

        // Keep authored inline setters, including bound border shorthands, in their original order.
        foreach (var style in inline)
        {
            winners.Remove(style.Name);
            if (SlssPropertyRegistry.GetBorderFields(style.Name) is { } fields)
            {
                foreach (var field in fields)
                    winners.Remove(field);
            }
        }

        inline.InsertRange(0, winners.Values);
    }

    private static void ApplyOverrides(List<SlmlStyle> styles, List<SlmlStyle> overrides)
    {
        foreach (var style in overrides)
        {
            var fields = SlssPropertyRegistry.GetBorderFields(style.Name);
            styles.RemoveAll(existing => existing.Name == style.Name || fields?.Contains(existing.Name) == true);
        }

        styles.AddRange(overrides);
    }

    private static SlmlStyle? ReadTextContent(XElement element, string source)
    {
        var body = new StringBuilder();
        XText? firstText = null;
        foreach (var child in element.Nodes())
        {
            if (child is XComment)
                continue;
            if (child is not XText text)
                throw SlmlValidator.Error(source, child, "Only text is allowed inside a Text element.");

            body.Append(text.Value);
            if (!string.IsNullOrWhiteSpace(text.Value))
                firstText ??= text;
        }

        if (firstText is null)
            return null;
        if (element.Attribute("Content") is { } attribute)
            throw SlmlValidator.Error(source, attribute, "Choose either the Content attribute or literal body text.");

        var (line, column) = SlmlParser.GetLocation(firstText);
        return new SlmlStyle("Content", body.ToString().Trim(), null, $"{source}, line {line}, column {column}. Text body.");
    }

    private static SlmlStyle ReadStyle(XElement element, XAttribute attribute, SlmlElementType type, MarkupScope scope)
    {
        var source = scope.Document.Source;
        SlmlValidator.ValidateProperty(element, attribute, type, source);
        var name = attribute.Name.ToString();
        var location = AttributeLocation(source, attribute);
        var value = attribute.Value;
        try
        {
            if (value.StartsWith("{}", StringComparison.Ordinal))
                return new SlmlStyle(name, StyleParser.ParseLiteral(name, value.Substring(2)), null, location);

            if (name == "Content" && value.IndexOf('{') >= 0)
            {
                var (binding, template) = TextTemplateExpression.Parse(value, scope.Loop, scope.Component);
                return new SlmlStyle(name, null, binding, location, template);
            }

            if (!value.StartsWith("{", StringComparison.Ordinal))
                return new SlmlStyle(name, StyleParser.ParseLiteral(name, value), null, location);

            if (SlmlValidator.IsCanvasSetting(name))
                throw new FormatException("Canvas settings require literal values.");

            if (TransitionParser.IsDeclaration(name))
                throw new FormatException("Transitions require literal values.");

            return new SlmlStyle(name, null, BindingExpression.Parse(value, allowFormat: false, scope.Loop, scope.Component), location);
        }
        catch (FormatException error)
        {
            throw SlmlValidator.Error(source, attribute, $"Attribute '{name}'. Value '{value}'. {error.Message}", error);
        }
    }

    private static string AttributeLocation(string source, XAttribute attribute)
    {
        var (line, column) = SlmlParser.GetLocation(attribute);
        return $"{source}, line {line}, column {column}. Attribute '{attribute.Name}'.";
    }
}
