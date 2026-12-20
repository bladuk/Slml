package io.github.bladuk.slml;

import com.intellij.codeInspection.InspectionSuppressor;
import com.intellij.codeInspection.SuppressQuickFix;
import com.intellij.openapi.project.DumbAware;
import com.intellij.psi.PsiElement;
import com.intellij.psi.css.CssDeclaration;
import com.intellij.psi.util.PsiTreeUtil;
import org.jetbrains.annotations.NotNull;
import org.jetbrains.annotations.Nullable;

public final class SlssInspectionSuppressor implements InspectionSuppressor, DumbAware
{
    @Override
    public boolean isSuppressedFor(@NotNull PsiElement element, @NotNull String toolId)
    {
        if (!toolId.equals("CssUnknownProperty") && !toolId.equals("CssInvalidPropertyValue"))
            return false;

        var file = element.getContainingFile();
        if (file == null || file.getViewProvider().getVirtualFile().getFileType() != SlssFileType.INSTANCE)
            return false;

        // The SLSS runtime defines its own values, such as text-align: middle-center.
        CssDeclaration declaration = PsiTreeUtil.getParentOfType(element, CssDeclaration.class, false);
        return declaration != null && SlssCompletionContributor.isKnownProperty(declaration.getPropertyName());
    }

    @Override
    public SuppressQuickFix @NotNull [] getSuppressActions(@Nullable PsiElement element, @NotNull String toolId)
    {
        return SuppressQuickFix.EMPTY_ARRAY;
    }
}
