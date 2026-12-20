package io.github.bladuk.slml;

import com.intellij.openapi.vfs.LocalFileSystem;
import com.intellij.openapi.vfs.VfsUtilCore;
import com.intellij.openapi.vfs.VirtualFile;
import com.intellij.psi.PsiFile;
import com.intellij.psi.PsiManager;
import com.intellij.psi.xml.XmlFile;
import com.intellij.psi.xml.XmlTag;

import java.util.HashMap;
import java.util.LinkedHashSet;
import java.util.List;
import java.util.Map;
import java.util.Set;

final class SlmlMarkup
{
    static final List<String> BindingRoots = List.of("Global", "Player", "Local");
    static final List<String> ShortBindingRoots = List.of("Global", "Player", "Local", "global", "player", "local");
    static final String LoopDirective = "sl-for";
    private static final Set<String> BuiltinTags = Set.of("Canvas", "Element", "Text", "Stylesheet", "Component", "Prop", "Slot");
    private static final List<String> PropTypes = List.of("bool", "byte", "sbyte", "short", "ushort", "int", "uint", "long",
        "ulong", "float", "double", "decimal", "char", "string", "object", "nint", "nuint");

    // Keep property names in sync with the core style registry and compiler element rules.
    private static final Map<String, List<String>> Styles = Map.ofEntries(
        style("Transition", "none"), style("Transition.Enter", "none"), style("Transition.Exit", "none"),
        style("Display.Opacity"),
        style("Display.Visibility", "Visible", "Hidden"),
        style("Display.Overflow", "Visible", "Hidden"),
        style("Position.Position", "Relative", "Absolute"),
        style("Position.Top"), style("Position.Bottom"), style("Position.Left"), style("Position.Right"),
        style("Flex.Basis"), style("Flex.Shrink"), style("Flex.Grow"),
        style("Flex.Direction", "Column", "ColumnReverse", "Row", "RowReverse"),
        style("Flex.Wrap", "NoWrap", "Wrap", "WrapReverse"),
        style("Align.AlignItems", "Auto", "FlexStart", "Center", "FlexEnd", "Stretch"),
        style("Align.AlignSelf", "Auto", "FlexStart", "Center", "FlexEnd", "Stretch"),
        style("Align.AlignContent", "Auto", "FlexStart", "Center", "FlexEnd", "Stretch"),
        style("Align.JustifyContent", "FlexStart", "Center", "FlexEnd", "SpaceBetween", "SpaceAround", "SpaceEvenly"),
        style("Size.Width"), style("Size.Height"), style("Size.MinWidth"), style("Size.MinHeight"),
        style("Size.MaxWidth"), style("Size.MaxHeight"),
        style("Spacing.MarginTop"), style("Spacing.MarginBottom"), style("Spacing.MarginLeft"), style("Spacing.MarginRight"),
        style("Spacing.PaddingTop"), style("Spacing.PaddingBottom"), style("Spacing.PaddingLeft"), style("Spacing.PaddingRight"),
        style("Background.Color"),
        style("Border.Color"), style("Border.TopColor"), style("Border.BottomColor"),
        style("Border.LeftColor"), style("Border.RightColor"),
        style("Border.Width"), style("Border.TopWidth"), style("Border.BottomWidth"),
        style("Border.LeftWidth"), style("Border.RightWidth"),
        style("Border.Radius"), style("Border.TopLeftRadius"), style("Border.TopRightRadius"),
        style("Border.BottomLeftRadius"), style("Border.BottomRightRadius"),
        style("Text.Font", "Default", "LiberationSans", "RobotoRegular", "RobotoItalic", "RobotoBold", "RobotoBoldItalic",
            "RobotoLight", "RobotoLightItalic", "RobotoMedium", "RobotoMediumItalic", "RobotoThin", "RobotoThinItalic",
            "RobotoMonoRegular", "RobotoMonoItalic", "RobotoMonoBold", "RobotoMonoBoldItalic", "RobotoMonoLight",
            "RobotoMonoLightItalic", "RobotoMonoMedium", "RobotoMonoMediumItalic", "RobotoMonoThin", "RobotoMonoThinItalic"),
        style("Text.FontStyle", "Normal", "Bold", "Italic", "BoldAndItalic"),
        style("Text.Align", "UpperLeft", "UpperCenter", "UpperRight", "MiddleLeft", "MiddleCenter", "MiddleRight",
            "LowerLeft", "LowerCenter", "LowerRight"),
        style("Text.Wrap", "Normal", "NoWrap", "Pre", "PreWrap"),
        style("Text.Overflow", "Clip", "Ellipsis"),
        style("Text.FontSize"), style("Text.LetterSpacing"), style("Text.WordSpacing"), style("Text.ParagraphSpacing"),
        style("Text.OutlineWidth"), style("Text.Color"), style("Text.OutlineColor")
    );

    private static final Map<String, List<String>> CanvasAttributes = withStyles(Map.of(
        "DefaultVisibility", List.of("Hidden", "Visible"),
        "sl-if", List.of(),
        "SortOrder", List.of()));
    private static final Map<String, List<String>> ElementAttributes = withStyles(Map.of(
        "Display.Display", List.of("Flex", "None"),
        "sl-if", List.of(), "sl-if-else", List.of(), "sl-else", List.of(), LoopDirective, List.of()));
    private static final Map<String, List<String>> TextAttributes = withStyles(Map.of(
        "Display.Display", List.of("Flex", "None"),
        "sl-if", List.of(), "sl-if-else", List.of(), "sl-else", List.of(), LoopDirective, List.of(),
        "Content", List.of()));

    private SlmlMarkup()
    {
    }

    static boolean isSlml(PsiFile file)
    {
        String name = file.getName();
        return name.length() >= 5 && name.regionMatches(true, name.length() - 5, ".slml", 0, 5);
    }

    static List<String> childTags(String parent)
    {
        return switch (parent)
        {
            case "" -> List.of("Canvas", "Component");
            case "Canvas" -> List.of("Element", "Text", "Stylesheet", "Component");
            case "Component" -> List.of("Element", "Text", "Stylesheet", "Component", "Prop");
            case "Element", "Slot" -> List.of("Element", "Text");
            default -> List.of();
        };
    }

    static Set<String> childTags(XmlTag parent)
    {
        if (parent == null)
            return new LinkedHashSet<>(childTags(""));

        var name = parent.getName();
        if (name.equals("Component") && parent.getParentTag() != null)
            return Set.of();

        var tags = new LinkedHashSet<>(childTags(name));
        var imports = imports(root(parent));
        if (name.equals("Canvas") || name.equals("Element") || name.equals("Slot")
            || imports.containsKey(name) && acceptsContent(imports.get(name)))
        {
            tags.add("Element");
            tags.add("Text");
            tags.addAll(imports.keySet());
            if (root(parent).getName().equals("Component") && !name.equals("Slot"))
                tags.add("Slot");
        }

        return tags;
    }

    static Map<String, List<String>> attributes(String tag)
    {
        return switch (tag)
        {
            case "Canvas" -> CanvasAttributes;
            case "Element" -> ElementAttributes;
            case "Text" -> TextAttributes;
            case "Stylesheet" -> Map.of("Source", List.of());
            case "Component" -> Map.of("Source", List.of(), "Name", List.of());
            case "Prop" -> Map.of("Name", List.of(), "Type", PropTypes, "Default", List.of(), "Optional", List.of("true", "false"));
            default -> Map.of();
        };
    }

    static Map<String, List<String>> attributes(XmlTag tag)
    {
        if (tag.getName().equals("Component") && tag.getParentTag() == null)
            return Map.of();
        XmlTag declaration = imports(root(tag)).get(tag.getName());
        if (declaration == null)
            return attributes(tag.getName());

        XmlTag definition = resolveDefinition(declaration);
        XmlTag rendered = renderedRoot(definition);
        var values = new HashMap<>(rendered != null && rendered.getName().equals("Text") ? TextAttributes : ElementAttributes);
        for (String prop : propNames(definition))
            values.put(prop, List.of());
        return values;
    }

    static boolean allowsBinding(XmlTag tag, String attribute)
    {
        if (tag.getName().equals("Component") || tag.getName().equals("Prop") || tag.getName().equals("Stylesheet"))
            return false;
        if (attribute.equals("DefaultVisibility") || attribute.equals("SortOrder"))
            return imports(root(tag)).containsKey(tag.getName());
        if (attribute.equals("Transition.Enter") || attribute.equals("Transition.Exit"))
            return false;
        if (attribute.equals("Transition"))
        {
            XmlTag declaration = imports(root(tag)).get(tag.getName());
            return declaration != null && propNames(resolveDefinition(declaration)).contains(attribute);
        }

        return !attribute.equals("Id") && !attribute.equals("Class")
            && !attribute.equals(LoopDirective) && !isCondition(attribute);
    }

    static boolean allowsInterpolation(XmlTag tag, String attribute)
    {
        if (!attribute.equals("Content"))
            return false;
        if (tag.getName().equals("Text"))
            return true;
        XmlTag declaration = imports(root(tag)).get(tag.getName());
        XmlTag definition = declaration == null ? null : resolveDefinition(declaration);
        XmlTag rendered = renderedRoot(definition);
        return rendered != null && rendered.getName().equals("Text") && !propNames(definition).contains(attribute);
    }

    static Set<String> visibleProps(XmlTag tag)
    {
        return propNames(root(tag));
    }

    static boolean isCondition(String attribute)
    {
        return attribute.equals("sl-if") || attribute.equals("sl-if-else") || attribute.equals("sl-else");
    }

    static Set<String> visibleAliases(XmlTag tag, boolean includeSelf)
    {
        Set<String> aliases = new LinkedHashSet<>();
        for (XmlTag current = includeSelf ? tag : tag.getParentTag(); current != null; current = current.getParentTag())
        {
            if (!current.getName().equals("Text") && !current.getName().equals("Element")
                && !imports(root(current)).containsKey(current.getName()))
                continue;

            String loop = current.getAttributeValue(LoopDirective);
            if (loop == null)
                continue;

            var declaration = SlmlSyntax.loopDeclaration(loop);
            if (declaration == null)
                continue;

            aliases.add(declaration.group(SlmlSyntax.loopItemGroup(declaration)));
            String index = declaration.group("index");
            if (index != null)
                aliases.add(index);
        }

        return aliases;
    }

    static boolean isScopedPath(String root, String path, Set<String> aliases, boolean explicitBinding)
    {
        return isScopedPath(root, path, aliases, Set.of(), explicitBinding);
    }

    static boolean isScopedPath(String root, String path, Set<String> aliases, Set<String> props, boolean explicitBinding)
    {
        List<String> roots = explicitBinding ? BindingRoots : ShortBindingRoots;
        if (aliases.contains(root) || roots.contains(root) && !path.isEmpty())
            return true;
        if (path.isEmpty() || !(root.equals("Props") || !explicitBinding && root.equals("props")))
            return false;
        int next = path.indexOf('.', 1);
        return props.contains(next < 0 ? path.substring(1) : path.substring(1, next));
    }

    private static XmlTag root(XmlTag tag)
    {
        while (tag.getParentTag() != null)
            tag = tag.getParentTag();
        return tag;
    }

    private static Map<String, XmlTag> imports(XmlTag root)
    {
        var imports = new HashMap<String, XmlTag>();
        for (XmlTag declaration : root.findSubTags("Component"))
        {
            String name = declaration.getAttributeValue("Name");
            String source = declaration.getAttributeValue("Source");
            if (name != null && !name.isBlank() && !BuiltinTags.contains(name) && source != null && !source.isBlank())
                imports.putIfAbsent(name, declaration);
        }
        return imports;
    }

    private static XmlTag resolveDefinition(XmlTag declaration)
    {
        String source = declaration.getAttributeValue("Source");
        if (source == null || source.isBlank())
            return null;

        var original = declaration.getContainingFile().getOriginalFile().getVirtualFile();
        if (original == null || original.getParent() == null)
            return null;

        var psi = PsiManager.getInstance(declaration.getProject());
        var reference = source.strip();
        var directory = original.getParent();
        VirtualFile file = reference.startsWith("manifest:")
            ? findManifestFile(directory, reference.substring("manifest:".length()), psi)
            : findDiskFile(directory, reference);
        if (file == null || !(psi.findFile(file) instanceof XmlFile xml))
            return null;
        XmlTag definition = xml.getRootTag();
        return definition != null && definition.getName().equals("Component") ? definition : null;
    }

    private static VirtualFile findDiskFile(VirtualFile directory, String reference)
    {
        var path = reference.replace('\\', '/');
        return path.startsWith("/") || path.matches("^[A-Za-z]:/.*")
            ? LocalFileSystem.getInstance().findFileByPath(path)
            : VfsUtilCore.findRelativeFile(path, directory);
    }

    private static VirtualFile findManifestFile(VirtualFile directory, String name, PsiManager psi)
    {
        // Resolve literal LogicalName metadata from the nearest project. MSBuild evaluation stays with the compiler's caller.
        for (var folder = directory; folder != null; folder = folder.getParent())
        {
            var matches = new LinkedHashSet<VirtualFile>();
            boolean hasProject = false;
            for (VirtualFile file : folder.getChildren())
            {
                if (file.isDirectory() || !file.getName().endsWith(".csproj"))
                    continue;

                hasProject = true;
                if (!(psi.findFile(file) instanceof XmlFile project) || project.getRootTag() == null)
                    continue;

                for (XmlTag group : project.getRootTag().findSubTags("ItemGroup"))
                {
                    for (XmlTag embedded : group.findSubTags("EmbeddedResource"))
                    {
                        String logicalName = embedded.getAttributeValue("LogicalName");
                        XmlTag logicalNameTag = embedded.findFirstSubTag("LogicalName");
                        if (logicalName == null && logicalNameTag != null)
                            logicalName = logicalNameTag.getValue().getTrimmedText();
                        String include = embedded.getAttributeValue("Include");
                        if (name.equals(logicalName) && include != null && !include.isBlank())
                        {
                            VirtualFile target = findDiskFile(folder, include);
                            if (target != null)
                                matches.add(target);
                        }
                    }
                }
            }
            if (hasProject)
                return matches.size() == 1 ? matches.iterator().next() : null;
        }
        return null;
    }

    private static XmlTag renderedRoot(XmlTag definition)
    {
        if (definition != null)
        {
            for (XmlTag tag : definition.getSubTags())
            {
                if (tag.getName().equals("Element") || tag.getName().equals("Text"))
                    return tag;
            }
        }
        return null;
    }

    private static Set<String> propNames(XmlTag definition)
    {
        var names = new LinkedHashSet<String>();
        if (definition != null && definition.getName().equals("Component"))
        {
            for (XmlTag prop : definition.findSubTags("Prop"))
            {
                String name = prop.getAttributeValue("Name");
                if (name != null && !name.isEmpty() && SlmlSyntax.isIdentifierPrefix(name))
                    names.add(name);
            }
        }
        return names;
    }

    private static boolean acceptsContent(XmlTag declaration)
    {
        XmlTag definition = resolveDefinition(declaration);
        return definition == null || containsSlot(definition);
    }

    private static boolean containsSlot(XmlTag tag)
    {
        for (XmlTag child : tag.getSubTags())
        {
            if (child.getName().equals("Slot") || containsSlot(child))
                return true;
        }
        return false;
    }

    static String borderShorthand(String name)
    {
        if (!name.startsWith("Border."))
            return "";
        if (name.endsWith("Color"))
            return "Border.Color";
        if (name.endsWith("Width"))
            return "Border.Width";
        return "Border.Radius";
    }

    private static Map.Entry<String, List<String>> style(String name, String... values)
    {
        return Map.entry(name, List.of(values));
    }

    private static Map<String, List<String>> withStyles(Map<String, List<String>> specialAttributes)
    {
        Map<String, List<String>> attributes = new HashMap<>(Styles);
        attributes.put("Id", List.of());
        attributes.put("Class", List.of());
        attributes.putAll(specialAttributes);
        return Map.copyOf(attributes);
    }
}
