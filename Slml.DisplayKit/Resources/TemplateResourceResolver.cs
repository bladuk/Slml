using System.IO;

namespace Slml.DisplayKit.Resources;

internal static class TemplateResourceResolver
{
    public static (string ResourceName, Stream Stream) OpenFile(string referringResourceName, string reference)
    {
        var directory = Path.GetDirectoryName(referringResourceName) ?? string.Empty;
        var path = Path.GetFullPath(Path.Combine(directory, reference));

        return (path, File.OpenRead(path));
    }
}
