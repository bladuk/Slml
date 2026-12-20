package io.github.bladuk.slml;

import com.intellij.ide.highlighter.DomSupportEnabled;
import com.intellij.ide.highlighter.XmlFileType;
import com.intellij.lang.xml.XMLLanguage;
import com.intellij.openapi.fileTypes.LanguageFileType;
import com.intellij.openapi.project.Project;
import com.intellij.openapi.vfs.VirtualFile;

import javax.swing.Icon;
import java.nio.charset.Charset;

public final class SlmlFileType extends LanguageFileType implements DomSupportEnabled
{
    public static final SlmlFileType INSTANCE = new SlmlFileType();

    private SlmlFileType()
    {
        super(XMLLanguage.INSTANCE, true);
    }

    @Override
    public String getName() { return "SLML"; }

    @Override
    public String getDescription() { return "SLML markup"; }

    @Override
    public String getDefaultExtension() { return "slml"; }

    @Override
    public Icon getIcon() { return XmlFileType.INSTANCE.getIcon(); }

    @Override
    public String getCharset(VirtualFile file, byte[] content)
    {
        return XmlFileType.INSTANCE.getCharset(file, content);
    }

    @Override
    public Charset extractCharsetFromFileContent(Project project, VirtualFile file, CharSequence content)
    {
        return XmlFileType.INSTANCE.extractCharsetFromFileContent(project, file, content);
    }
}
