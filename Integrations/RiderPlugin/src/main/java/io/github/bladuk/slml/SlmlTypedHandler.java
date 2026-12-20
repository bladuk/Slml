package io.github.bladuk.slml;

import com.intellij.codeInsight.AutoPopupController;
import com.intellij.codeInsight.editorActions.TypedHandlerDelegate;
import com.intellij.openapi.editor.Editor;
import com.intellij.openapi.project.Project;
import com.intellij.psi.PsiFile;
import com.intellij.psi.util.PsiTreeUtil;
import com.intellij.psi.xml.XmlAttribute;
import com.intellij.psi.xml.XmlAttributeValue;
import org.jetbrains.annotations.NotNull;

public final class SlmlTypedHandler extends TypedHandlerDelegate
{
    @Override
    public @NotNull Result charTyped(char character, @NotNull Project project, @NotNull Editor editor, @NotNull PsiFile file)
    {
        if ((character == '{' || character == ' ') && SlmlMarkup.isSlml(file))
        {
            String prefix = character == '{' ? "{" : SlmlSyntax.BindingPrefix;
            int offset = editor.getCaretModel().getOffset();
            if (offset >= prefix.length() && prefix.contentEquals(editor.getDocument().getCharsSequence()
                .subSequence(offset - prefix.length(), offset)))
            {
                AutoPopupController.getInstance(project).scheduleAutoPopup(editor, committedFile -> {
                    XmlAttributeValue value = PsiTreeUtil.getParentOfType(
                        committedFile.findElementAt(offset - 1), XmlAttributeValue.class);
                    if (value == null || !(value.getParent() instanceof XmlAttribute attribute))
                        return false;

                    String name = attribute.getName();
                    int start = value.getValueTextRange().getStartOffset();
                    return SlmlMarkup.allowsBinding(attribute.getParent(), name) && start <= offset - prefix.length()
                        && SlmlSyntax.activeBinding(editor.getDocument().getCharsSequence().subSequence(start, offset).toString(),
                            SlmlMarkup.allowsInterpolation(attribute.getParent(), name)) != null;
                });
            }
        }
        return Result.CONTINUE;
    }
}
