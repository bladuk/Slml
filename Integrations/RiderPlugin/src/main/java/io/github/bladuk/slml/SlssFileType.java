package io.github.bladuk.slml;

import com.intellij.openapi.fileTypes.LanguageFileType;
import com.intellij.psi.css.CssFileType;

import javax.swing.Icon;

public final class SlssFileType extends LanguageFileType
{
    public static final SlssFileType INSTANCE = new SlssFileType();

    private SlssFileType()
    {
        super(CssFileType.INSTANCE.getLanguage(), true);
    }

    @Override
    public String getName() { return "SLSS"; }

    @Override
    public String getDescription() { return "SLSS stylesheet"; }

    @Override
    public String getDefaultExtension() { return "slss"; }

    @Override
    public Icon getIcon() { return CssFileType.INSTANCE.getIcon(); }
}
