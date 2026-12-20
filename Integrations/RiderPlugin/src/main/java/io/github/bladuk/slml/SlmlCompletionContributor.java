package io.github.bladuk.slml;

import com.intellij.codeInsight.AutoPopupController;
import com.intellij.codeInsight.completion.CompletionContributor;
import com.intellij.codeInsight.completion.CompletionParameters;
import com.intellij.codeInsight.completion.CompletionResultSet;
import com.intellij.codeInsight.completion.CompletionType;
import com.intellij.codeInsight.completion.InsertionContext;
import com.intellij.codeInsight.completion.XmlAttributeInsertHandler;
import com.intellij.codeInsight.completion.XmlTagInsertHandler;
import com.intellij.codeInsight.lookup.LookupElementBuilder;
import com.intellij.openapi.editor.Document;
import com.intellij.openapi.project.DumbAware;
import com.intellij.psi.PsiElement;
import com.intellij.psi.PsiWhiteSpace;
import com.intellij.psi.util.PsiTreeUtil;
import com.intellij.psi.xml.XmlAttribute;
import com.intellij.psi.xml.XmlAttributeValue;
import com.intellij.psi.xml.XmlComment;
import com.intellij.psi.xml.XmlText;
import com.intellij.psi.xml.XmlTag;
import com.intellij.psi.xml.XmlToken;
import com.intellij.psi.xml.XmlTokenType;
import org.jetbrains.annotations.NotNull;

import java.util.HashSet;
import java.util.List;
import java.util.Set;

public final class SlmlCompletionContributor extends CompletionContributor implements DumbAware
{
    @Override
    public void fillCompletionVariants(@NotNull CompletionParameters parameters, @NotNull CompletionResultSet result)
    {
        if (parameters.getCompletionType() != CompletionType.BASIC || !SlmlMarkup.isSlml(parameters.getOriginalFile()))
            return;

        PsiElement position = parameters.getPosition();
        XmlAttributeValue value = PsiTreeUtil.getParentOfType(position, XmlAttributeValue.class);
        if (value != null)
        {
            completeValue(parameters, result, value);
            return;
        }

        if (!(position instanceof XmlToken token) || token.getTokenType() != XmlTokenType.XML_NAME)
            return;

        int offsetInToken = parameters.getOffset() - token.getTextOffset();
        String prefix = token.getText().substring(0, offsetInToken);
        if (token.getParent() instanceof XmlTag tag &&
            token.getPrevSibling() instanceof XmlToken previous && previous.getTokenType() == XmlTokenType.XML_START_TAG_START)
        {
            XmlTag parent = tag.getParentTag();
            CompletionResultSet tags = result.withPrefixMatcher(prefix);
            for (String name : SlmlMarkup.childTags(parent))
                tags.addElement(LookupElementBuilder.create(name).withInsertHandler(XmlTagInsertHandler.INSTANCE));
            tags.stopHere();
        }
        else if (token.getParent() instanceof XmlAttribute attribute && token == attribute.getNameElement())
        {
            completeAttributeNames(result.withPrefixMatcher(prefix), attribute);
        }
    }

    private static void completeAttributeNames(CompletionResultSet result, XmlAttribute attribute)
    {
        XmlTag tag = attribute.getParent();
        Set<String> used = new HashSet<>();
        for (XmlAttribute existing : tag.getAttributes())
        {
            if (existing != attribute)
                used.add(existing.getName());
        }

        for (String name : SlmlMarkup.attributes(tag).keySet())
        {
            if (!used.contains(name) && !overlapsBorderProperty(name, used) && allowsDirective(tag, name, used))
                result.addElement(LookupElementBuilder.create(name).withInsertHandler(XmlAttributeInsertHandler.INSTANCE));
        }
        result.stopHere();
    }

    private static boolean allowsDirective(XmlTag tag, String name, Set<String> used)
    {
        if (name.equals(SlmlMarkup.LoopDirective))
            return !used.contains("sl-if-else") && !used.contains("sl-else");
        if (!SlmlMarkup.isCondition(name))
            return true;
        if (used.stream().anyMatch(SlmlMarkup::isCondition))
            return false;
        if (name.equals("sl-if"))
            return true;
        if (used.contains(SlmlMarkup.LoopDirective))
            return false;

        PsiElement previous = tag.getPrevSibling();
        while (previous instanceof PsiWhiteSpace || previous instanceof XmlComment ||
            previous instanceof XmlText text && text.getText().isBlank() ||
            previous instanceof XmlTag declaration &&
                (declaration.getName().equals("Stylesheet") || declaration.getName().equals("Component")))
            previous = previous.getPrevSibling();

        return previous instanceof XmlTag sibling &&
            (sibling.getAttribute("sl-if") != null || sibling.getAttribute("sl-if-else") != null) &&
            sibling.getAttribute("sl-else") == null && sibling.getAttribute(SlmlMarkup.LoopDirective) == null;
    }

    private static boolean overlapsBorderProperty(String name, Set<String> used)
    {
        String shorthand = SlmlMarkup.borderShorthand(name);
        if (shorthand.isEmpty())
            return false;
        if (!shorthand.equals(name))
            return used.contains(shorthand);
        return used.stream().anyMatch(existing -> shorthand.equals(SlmlMarkup.borderShorthand(existing)));
    }

    private static void completeValue(CompletionParameters parameters, CompletionResultSet result, XmlAttributeValue value)
    {
        if (!(value.getParent() instanceof XmlAttribute attribute))
            return;

        String name = attribute.getName();
        XmlTag tag = attribute.getParent();
        List<String> literals = SlmlMarkup.attributes(tag).getOrDefault(name, List.of());

        int start = value.getValueTextRange().getStartOffset();
        int offset = parameters.getOffset();
        if (offset < start)
            return;
        String prefix = parameters.getEditor().getDocument().getCharsSequence().subSequence(start, offset).toString();
        var props = SlmlMarkup.visibleProps(tag);
        if (name.equals(SlmlMarkup.LoopDirective))
        {
            var declaration = SlmlSyntax.loopDeclaration(prefix);
            if (declaration != null)
                completeRoots(result, prefix.substring(declaration.end()), SlmlMarkup.visibleAliases(tag, false), props, true, 0);
            result.stopHere();
            return;
        }
        if (SlmlMarkup.isCondition(name))
        {
            if (!name.equals("sl-else"))
                completeCondition(result, prefix, SlmlMarkup.visibleAliases(tag, true), props);
            result.stopHere();
            return;
        }
        if (prefix.startsWith("{}"))
            return;

        boolean bindingAllowed = SlmlMarkup.allowsBinding(tag, name);
        var binding = bindingAllowed ? SlmlSyntax.activeBinding(prefix, SlmlMarkup.allowsInterpolation(tag, name)) : null;
        if (binding != null)
        {
            String fragment = prefix.substring(binding.start());
            if (!binding.explicit() && SlmlSyntax.BindingPrefix.startsWith(fragment))
                suggestBindingWrapper(result, fragment);

            completeRoots(result, binding.root(), SlmlMarkup.visibleAliases(tag, true), props, !binding.explicit(), binding.braces());
            result.stopHere();
            return;
        }

        if (bindingAllowed && prefix.isEmpty())
            suggestBindingWrapper(result, prefix);
        if (!prefix.startsWith("{"))
        {
            CompletionResultSet values = result.withPrefixMatcher(prefix.stripLeading());
            for (String literal : literals)
                values.addElement(LookupElementBuilder.create(literal));
        }
        if (!literals.isEmpty() || prefix.startsWith("{"))
            result.stopHere();
    }

    private static void suggestBindingWrapper(CompletionResultSet result, String prefix)
    {
        result.withPrefixMatcher(prefix).addElement(LookupElementBuilder.create(SlmlSyntax.BindingPrefix)
            .withPresentableText("{Binding …}")
            .withInsertHandler((context, item) -> AutoPopupController.getInstance(context.getProject())
                .scheduleAutoPopup(context.getEditor())));
    }

    private static void completeCondition(CompletionResultSet result, String prefix, Set<String> aliases, Set<String> props)
    {
        char quote = 0;
        boolean escaped = false;
        String decoded = prefix.replace("&quot;", "\"").replace("&apos;", "'");
        for (char character : decoded.toCharArray())
        {
            if (escaped)
                escaped = false;
            else if (quote != 0 && character == '\\')
                escaped = true;
            else if (character == quote)
                quote = 0;
            else if (quote == 0 && (character == '\'' || character == '"'))
                quote = character;
        }
        if (quote != 0)
            return;

        // Match the current operand, so escaped XML operators before it do not block completion.
        int start = prefix.length();
        while (start > 0 && (Character.isLetterOrDigit(prefix.charAt(start - 1)) || prefix.charAt(start - 1) == '_' || prefix.charAt(start - 1) == '.'))
            start--;
        String token = prefix.substring(start);
        completeRoots(result, token, aliases, props, true, 0);
        if (!SlmlSyntax.isIdentifierPrefix(token))
            return;

        CompletionResultSet values = result.withPrefixMatcher(token);
        for (String literal : List.of("true", "false", "null"))
            values.addElement(LookupElementBuilder.create(literal));
    }

    private static void completeRoots(CompletionResultSet result, String prefix, Set<String> aliases, Set<String> props,
        boolean allowLowercase, int closingBraces)
    {
        String propPrefix = SlmlSyntax.propNamePrefix(prefix, allowLowercase, aliases);
        if (propPrefix != null)
        {
            var matches = result.withPrefixMatcher(propPrefix);
            for (String prop : props)
                matches.addElement(LookupElementBuilder.create(prop)
                    .withInsertHandler((context, item) -> finishPathRoot(context, false, closingBraces)));
            return;
        }
        if (!SlmlSyntax.isIdentifierPrefix(prefix))
            return;

        CompletionResultSet roots = result.withPrefixMatcher(prefix);
        for (String alias : aliases)
            roots.addElement(LookupElementBuilder.create(alias)
                .withInsertHandler((context, item) -> finishPathRoot(context, false, closingBraces)));

        for (String root : allowLowercase ? SlmlMarkup.ShortBindingRoots : SlmlMarkup.BindingRoots)
        {
            if (!aliases.contains(root))
                roots.addElement(LookupElementBuilder.create(root).withTailText(".")
                    .withInsertHandler((context, item) -> finishPathRoot(context, true, closingBraces)));
        }

        if (!props.isEmpty())
        {
            for (String root : allowLowercase ? List.of("Props", "props") : List.of("Props"))
            {
                if (!aliases.contains(root))
                    roots.addElement(LookupElementBuilder.create(root).withTailText(".")
                        .withInsertHandler((context, item) -> {
                            finishPathRoot(context, true, closingBraces);
                            AutoPopupController.getInstance(context.getProject()).scheduleAutoPopup(context.getEditor());
                        }));
            }
        }
    }

    private static void finishPathRoot(InsertionContext context, boolean addDot, int closingBraces)
    {
        Document document = context.getDocument();
        int tail = context.getTailOffset();
        if (addDot)
        {
            CharSequence text = document.getCharsSequence();
            if (tail == text.length() || text.charAt(tail) != '.')
                document.insertString(tail, ".");
            tail++;
            if (context.getCompletionChar() == '.')
                context.setAddCompletionChar(false);
        }

        if (closingBraces > 0)
        {
            CharSequence text = document.getCharsSequence();
            int end = tail;
            while (end < text.length() && text.charAt(end) == '}' && end - tail < closingBraces)
                end++;
            if (end - tail < closingBraces && (end == text.length() || text.charAt(end) == '"' || text.charAt(end) == '\''))
                document.insertString(end, "}".repeat(closingBraces - (end - tail)));
        }

        context.setTailOffset(tail);
        context.getEditor().getCaretModel().moveToOffset(tail);
    }
}
