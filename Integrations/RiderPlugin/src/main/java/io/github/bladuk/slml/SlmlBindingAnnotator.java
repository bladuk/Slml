package io.github.bladuk.slml;

import com.intellij.lang.annotation.AnnotationHolder;
import com.intellij.lang.annotation.Annotator;
import com.intellij.lang.annotation.HighlightSeverity;
import com.intellij.openapi.editor.DefaultLanguageHighlighterColors;
import com.intellij.openapi.editor.colors.TextAttributesKey;
import com.intellij.openapi.project.DumbAware;
import com.intellij.openapi.util.TextRange;
import com.intellij.psi.PsiElement;
import com.intellij.psi.xml.XmlAttribute;
import com.intellij.psi.xml.XmlAttributeValue;
import org.jetbrains.annotations.NotNull;

import java.util.Set;
import java.util.regex.Matcher;

public final class SlmlBindingAnnotator implements Annotator, DumbAware
{
    private static final Set<String> ConditionKeywords = Set.of("true", "false", "null", "Binding");
    private static final TextAttributesKey Braces = TextAttributesKey.createTextAttributesKey("SLML_BINDING_BRACES", DefaultLanguageHighlighterColors.BRACES);
    private static final TextAttributesKey Keyword = TextAttributesKey.createTextAttributesKey("SLML_BINDING_KEYWORD", DefaultLanguageHighlighterColors.KEYWORD);
    private static final TextAttributesKey Root = TextAttributesKey.createTextAttributesKey("SLML_BINDING_ROOT", DefaultLanguageHighlighterColors.PARAMETER);
    private static final TextAttributesKey Path = TextAttributesKey.createTextAttributesKey("SLML_BINDING_PATH", DefaultLanguageHighlighterColors.INSTANCE_FIELD);
    private static final TextAttributesKey StringLiteral = TextAttributesKey.createTextAttributesKey("SLML_CONDITION_STRING", DefaultLanguageHighlighterColors.STRING);
    private static final TextAttributesKey Number = TextAttributesKey.createTextAttributesKey("SLML_CONDITION_NUMBER", DefaultLanguageHighlighterColors.NUMBER);
    private static final TextAttributesKey Operator = TextAttributesKey.createTextAttributesKey("SLML_CONDITION_OPERATOR", DefaultLanguageHighlighterColors.OPERATION_SIGN);

    @Override
    public void annotate(@NotNull PsiElement element, @NotNull AnnotationHolder holder)
    {
        if (!(element instanceof XmlAttributeValue value) || !SlmlMarkup.isSlml(value.getContainingFile()) ||
            !(value.getParent() instanceof XmlAttribute attribute))
            return;

        TextRange range = value.getValueTextRange();
        String text = range.shiftLeft(value.getTextRange().getStartOffset()).substring(value.getText());
        String name = attribute.getName();
        var props = SlmlMarkup.visibleProps(attribute.getParent());
        int offset = range.getStartOffset();
        if (name.equals(SlmlMarkup.LoopDirective))
        {
            highlightLoop(holder, offset, text, SlmlMarkup.visibleAliases(attribute.getParent(), false), props);
            return;
        }
        if (SlmlMarkup.isCondition(name))
        {
            if (!name.equals("sl-else"))
                highlightCondition(holder, offset, text, SlmlMarkup.visibleAliases(attribute.getParent(), true), props);
            return;
        }
        if (!SlmlMarkup.allowsBinding(attribute.getParent(), name) || text.startsWith("{}") || text.indexOf('{') < 0)
            return;

        highlightBindings(holder, offset, text, SlmlMarkup.visibleAliases(attribute.getParent(), true), props,
            SlmlMarkup.allowsInterpolation(attribute.getParent(), name));
    }

    private static void highlightBindings(AnnotationHolder holder, int offset, String text, Set<String> aliases, Set<String> props,
        boolean content)
    {
        int start = text.indexOf('{');
        while (start >= 0)
        {
            int braces = text.startsWith("{{", start) ? 2 : 1;
            int end = text.indexOf('}', start + braces);
            if (end < 0 || braces == 2 && !text.startsWith("}}", end))
                return;
            if (!content && (start != 0 || end + braces != text.length()))
                return;

            Matcher body = SlmlSyntax.BindingBody.matcher(text).region(start + braces, end);
            if (body.matches())
            {
                boolean explicit = body.group("keyword") != null;
                if ((!explicit || braces == 1) && (content || body.group("format") == null)
                    && SlmlMarkup.isScopedPath(body.group("root"), body.group("path"), aliases, props, explicit))
                {
                    highlight(holder, offset + start, offset + start + braces, Braces);
                    highlight(holder, offset, body, "keyword", Keyword);
                    highlightPath(holder, offset, body);
                    highlight(holder, offset, body, "format", Number);
                    highlight(holder, offset + end, offset + end + braces, Braces);
                }
            }
            start = text.indexOf('{', end + braces);
        }
    }

    private static void highlightLoop(AnnotationHolder holder, int offset, String text, Set<String> aliases, Set<String> props)
    {
        Matcher declaration = SlmlSyntax.loopDeclaration(text);
        if (declaration == null)
            return;

        highlight(holder, offset, declaration, SlmlSyntax.loopItemGroup(declaration), Root);
        highlight(holder, offset, declaration, "index", Root);
        highlight(holder, offset, declaration, "keyword", Keyword);
        Matcher source = SlmlSyntax.PathToken.matcher(text).region(declaration.end(), text.length());
        if (source.matches() && SlmlMarkup.isScopedPath(source.group("root"), source.group("path"), aliases, props, false))
            highlightPath(holder, offset, source);
    }

    private static void highlightCondition(AnnotationHolder holder, int offset, String text, Set<String> aliases, Set<String> props)
    {
        Matcher matcher = SlmlSyntax.ConditionToken.matcher(text);
        while (matcher.find())
        {
            String root = matcher.group("root");
            if (root != null)
            {
                if (SlmlMarkup.isScopedPath(root, matcher.group("path"), aliases, props, false))
                    highlightPath(holder, offset, matcher);
                else if (matcher.group("path").isEmpty() && ConditionKeywords.contains(root))
                    highlight(holder, offset, matcher, "root", Keyword);
                continue;
            }

            String token = matcher.group();
            TextAttributesKey color = matcher.group("quote") != null ? StringLiteral
                : Character.isDigit(token.charAt(0)) || token.charAt(0) == '-' || token.charAt(0) == '+' ? Number
                : token.matches("[(){}]") ? Braces : Operator;
            highlight(holder, offset + matcher.start(), offset + matcher.end(), color);
        }
    }

    private static void highlightPath(AnnotationHolder holder, int offset, Matcher matcher)
    {
        highlight(holder, offset, matcher, "root", Root);
        highlight(holder, offset, matcher, "path", Path);
    }

    private static void highlight(AnnotationHolder holder, int offset, Matcher matcher, String group, TextAttributesKey color)
    {
        int start = matcher.start(group);
        if (start >= 0 && start < matcher.end(group))
            highlight(holder, offset + start, offset + matcher.end(group), color);
    }

    private static void highlight(AnnotationHolder holder, int start, int end, TextAttributesKey color)
    {
        holder.newSilentAnnotation(HighlightSeverity.INFORMATION)
            .range(new TextRange(start, end))
            .textAttributes(color)
            .create();
    }
}
