package io.github.bladuk.slml;

import com.intellij.codeInsight.highlighting.HighlightErrorFilter;
import com.intellij.openapi.project.DumbAware;
import com.intellij.psi.PsiErrorElement;
import com.intellij.psi.xml.XmlAttribute;
import com.intellij.psi.xml.XmlAttributeValue;
import com.intellij.psi.xml.XmlTag;
import org.jetbrains.annotations.NotNull;

public final class SlmlAttributeErrorFilter extends HighlightErrorFilter implements DumbAware
{
    @Override
    public boolean shouldHighlightErrorElement(@NotNull PsiErrorElement error)
    {
        if (!error.textMatches("&") || !(error.getParent() instanceof XmlAttributeValue value)
            || !(value.getParent() instanceof XmlAttribute attribute)
            || !(attribute.getNode().getTreeParent().getPsi() instanceof XmlTag))
            return true;

        var file = error.getContainingFile();
        if (!SlmlMarkup.isSlml(file))
            return true;

        // A numeric reference still needs to be well formed.
        var markup = file.getViewProvider().getContents();
        int next = error.getTextRange().getEndOffset();
        return next < markup.length() && markup.charAt(next) == '#';
    }
}
