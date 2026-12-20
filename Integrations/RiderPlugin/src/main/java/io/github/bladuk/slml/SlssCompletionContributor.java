package io.github.bladuk.slml;

import com.intellij.codeInsight.completion.CompletionContributor;
import com.intellij.codeInsight.completion.CompletionParameters;
import com.intellij.codeInsight.completion.CompletionResultSet;
import com.intellij.codeInsight.completion.CompletionType;
import com.intellij.codeInsight.completion.InsertionContext;
import com.intellij.codeInsight.lookup.LookupElementBuilder;
import com.intellij.openapi.project.DumbAware;
import com.intellij.psi.PsiComment;
import com.intellij.psi.PsiElement;
import com.intellij.psi.PsiWhiteSpace;
import com.intellij.psi.css.CssBlock;
import com.intellij.psi.css.CssDeclaration;
import com.intellij.psi.util.PsiTreeUtil;
import org.jetbrains.annotations.NotNull;

import java.util.List;
import java.util.Map;

public final class SlssCompletionContributor extends CompletionContributor implements DumbAware
{
    // Keep property names and literals in sync with SlssPropertyRegistry and StyleParser.
    private static final List<String> Properties = List.of(
        "opacity", "display", "visibility", "overflow", "position", "top", "right", "bottom", "left",
        "flex-basis", "flex-shrink", "flex-grow", "flex-direction", "flex-wrap", "align-items", "justify-content",
        "align-self", "align-content", "width", "height", "min-width", "min-height", "max-width", "max-height",
        "margin", "margin-top", "margin-right", "margin-bottom", "margin-left",
        "padding", "padding-top", "padding-right", "padding-bottom", "padding-left", "background", "background-color",
        "border-color", "border-top-color", "border-right-color", "border-bottom-color", "border-left-color",
        "border-width", "border-top-width", "border-right-width", "border-bottom-width", "border-left-width",
        "border-radius", "border-top-left-radius", "border-top-right-radius", "border-bottom-right-radius", "border-bottom-left-radius",
        "font-family", "font-style", "text-align", "white-space", "text-overflow", "font-size", "letter-spacing",
        "word-spacing", "paragraph-spacing", "text-outline-width", "color", "text-outline-color",
        "transition", "transition-enter", "transition-exit");
    private static final List<String> Visibility = List.of("visible", "hidden");
    private static final List<String> Alignment = List.of("auto", "flex-start", "center", "flex-end", "stretch");
    private static final List<String> Colors = List.of("aqua", "black", "blue", "fuchsia", "gray", "green", "lime",
        "maroon", "navy", "olive", "purple", "red", "silver", "teal", "white", "yellow", "transparent");
    private static final Map<String, List<String>> Values = Map.ofEntries(
        Map.entry("display", List.of("flex", "none")),
        Map.entry("visibility", Visibility), Map.entry("overflow", Visibility),
        Map.entry("position", List.of("relative", "absolute")),
        Map.entry("flex-direction", List.of("column", "column-reverse", "row", "row-reverse")),
        Map.entry("flex-wrap", List.of("nowrap", "wrap", "wrap-reverse")),
        Map.entry("align-items", Alignment), Map.entry("align-self", Alignment), Map.entry("align-content", Alignment),
        Map.entry("justify-content", List.of("flex-start", "center", "flex-end", "space-between", "space-around", "space-evenly")),
        Map.entry("font-family", List.of("default", "liberation-sans", "roboto-regular", "roboto-italic", "roboto-bold", "roboto-bold-italic",
            "roboto-light", "roboto-light-italic", "roboto-medium", "roboto-medium-italic", "roboto-thin", "roboto-thin-italic",
            "roboto-mono-regular", "roboto-mono-italic", "roboto-mono-bold", "roboto-mono-bold-italic", "roboto-mono-light",
            "roboto-mono-light-italic", "roboto-mono-medium", "roboto-mono-medium-italic", "roboto-mono-thin", "roboto-mono-thin-italic")),
        Map.entry("font-style", List.of("normal", "bold", "italic", "bold-and-italic")),
        Map.entry("text-align", List.of("upper-left", "upper-center", "upper-right", "middle-left", "middle-center", "middle-right",
            "lower-left", "lower-center", "lower-right")),
        Map.entry("white-space", List.of("normal", "nowrap", "pre", "pre-wrap")),
        Map.entry("text-overflow", List.of("clip", "ellipsis")),
        Map.entry("background", Colors), Map.entry("background-color", Colors), Map.entry("color", Colors),
        Map.entry("border-color", Colors), Map.entry("text-outline-color", Colors),
        Map.entry("border-top-color", Colors), Map.entry("border-right-color", Colors),
        Map.entry("border-bottom-color", Colors), Map.entry("border-left-color", Colors),
        Map.entry("transition", List.of("none")), Map.entry("transition-enter", List.of("none")),
        Map.entry("transition-exit", List.of("none")));

    static boolean isKnownProperty(String name)
    {
        return name != null && Properties.contains(name);
    }

    @Override
    public void fillCompletionVariants(@NotNull CompletionParameters parameters, @NotNull CompletionResultSet result)
    {
        if (parameters.getCompletionType() != CompletionType.BASIC ||
            parameters.getOriginalFile().getViewProvider().getVirtualFile().getFileType() != SlssFileType.INSTANCE)
            return;

        result.stopHere();
        PsiElement position = parameters.getPosition();
        if (PsiTreeUtil.getParentOfType(position, CssBlock.class) == null ||
            PsiTreeUtil.getParentOfType(position, PsiComment.class, false) != null)
            return;

        PsiElement previous = PsiTreeUtil.prevLeaf(position, true);
        while (previous instanceof PsiWhiteSpace || previous instanceof PsiComment)
            previous = PsiTreeUtil.prevLeaf(previous, true);
        if (previous == null)
            return;

        int start = position.getTextRange().getStartOffset();
        int offset = parameters.getOffset();
        if (start > offset)
            return;
        String prefix = parameters.getEditor().getDocument().getCharsSequence().subSequence(start, offset).toString();
        CompletionResultSet matches = result.withPrefixMatcher(prefix);
        switch (previous.getText())
        {
            case "{", ";" -> {
                for (String property : Properties)
                    matches.addElement(LookupElementBuilder.create(property)
                        .withInsertHandler((context, item) -> finishProperty(context)));
            }
            case ":" -> {
                CssDeclaration declaration = PsiTreeUtil.getParentOfType(previous, CssDeclaration.class);
                if (declaration != null && declaration.getPropertyName() != null)
                {
                    for (String value : Values.getOrDefault(declaration.getPropertyName(), List.of()))
                        matches.addElement(LookupElementBuilder.create(value));
                }
            }
        }
    }

    private static void finishProperty(InsertionContext context)
    {
        int tail = context.getTailOffset();
        CharSequence text = context.getDocument().getCharsSequence();
        int next = tail;
        while (next < text.length() && (text.charAt(next) == ' ' || text.charAt(next) == '\t'))
            next++;

        if (next == text.length() || text.charAt(next) != ':')
        {
            context.getDocument().insertString(tail, ": ");
            context.setTailOffset(tail + 2);
            context.getEditor().getCaretModel().moveToOffset(tail + 2);
        }

        if (context.getCompletionChar() == ':')
            context.setAddCompletionChar(false);
    }
}
