using System;
using System.IO;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Slml.Core.Parsing;

internal static class SlmlParser
{
    private const LoadOptions DocumentOptions = LoadOptions.SetLineInfo | LoadOptions.PreserveWhitespace;

    public static XElement Parse(Stream stream, string source, string rootName = "Canvas")
    {
        if (!stream.CanSeek)
        {
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            buffer.Position = 0;
            return Parse(buffer, source, rootName);
        }

        var start = stream.Position;
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
        };

        XDocument document;

        try
        {
            using var reader = XmlReader.Create(stream, settings);
            document = XDocument.Load(reader, DocumentOptions);
        }
        catch (XmlException error)
        {
            if (error.LineNumber == 0)
                throw InvalidXml(source, error);

            stream.Position = start;
            document = LoadWithLiteralAttributes(stream, source, settings, error);
        }

        return document.Root ?? throw new SlmlParseException(source, 0, 0, $"A {rootName} root is required.");
    }

    public static (int Line, int Column) GetLocation(XObject node)
    {
        var location = (IXmlLineInfo)node;
        return (location.LineNumber, node.Document?.Annotation<SlmlAttributeEscapes>()?.GetSourceColumn(location.LineNumber, location.LinePosition) ?? location.LinePosition);
    }

    private static XDocument LoadWithLiteralAttributes(Stream stream, string source, XmlReaderSettings settings, XmlException originalError)
    {
        string markup;
        try
        {
            markup = ReadMarkup(stream);
        }
        catch (DecoderFallbackException)
        {
            throw InvalidXml(source, originalError);
        }

        var escapes = new SlmlAttributeEscapes();
        var escapedMarkup = escapes.Escape(markup);
        var (firstLine, firstColumn) = escapes.FirstEscape;

        if (firstLine == 0 || originalError.LineNumber < firstLine ||
            originalError.LineNumber == firstLine && originalError.LinePosition < firstColumn)
            throw InvalidXml(source, originalError);

        try
        {
            using var input = new StringReader(escapedMarkup);
            using var reader = XmlReader.Create(input, settings);

            var document = XDocument.Load(reader, DocumentOptions);
            document.AddAnnotation(escapes);

            return document;
        }
        catch (XmlException error)
        {
            throw InvalidXml(source, error, escapes);
        }
    }

    private static string ReadMarkup(Stream stream)
    {
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);

        var encoding = (Encoding)ReadEncoding(buffer).Clone();
        encoding.DecoderFallback = DecoderFallback.ExceptionFallback;
        buffer.Position = 0;

        using var reader = new StreamReader(buffer, encoding, false);
        return reader.ReadToEnd();
    }

    private static Encoding ReadEncoding(MemoryStream buffer)
    {
        var bytes = buffer.GetBuffer();
        using var input = new MemoryStream(bytes, 0, (int)buffer.Length, writable: false);

        try
        {
            using var reader = new XmlTextReader(input);
            reader.DtdProcessing = DtdProcessing.Prohibit;
            reader.XmlResolver = null;

            if (reader.Read() && reader.Encoding is { } encoding)
                return encoding;
        }
        catch (XmlException)
        {
            // without an XML declaration, the first read can fail in a root attribute
        }

        if (buffer.Length < 4)
            return Encoding.UTF8;

        return (bytes[0], bytes[1], bytes[2], bytes[3]) switch
        {
            (0, 0, 0xFE, 0xFF) or (0, 0, 0, 0x3C) => new UTF32Encoding(bigEndian: true, byteOrderMark: true),
            (0xFF, 0xFE, 0, 0) or (0x3C, 0, 0, 0) => Encoding.UTF32,
            (0xFE, 0xFF, _, _) or (0, 0x3C, 0, _) => Encoding.BigEndianUnicode,
            (0xFF, 0xFE, _, _) or (0x3C, 0, _, 0) => Encoding.Unicode,
            _ => Encoding.UTF8,
        };
    }

    private static SlmlParseException InvalidXml(string source, XmlException error, SlmlAttributeEscapes? escapes = null)
    {
        var column = escapes?.GetSourceColumn(error.LineNumber, error.LinePosition) ?? error.LinePosition;
        var message = error.Message;

        if (column != error.LinePosition)
        {
            var positionSuffix = new XmlException(string.Empty, null, error.LineNumber, error.LinePosition).Message;

            if (message.EndsWith(positionSuffix, StringComparison.Ordinal))
                message = message.Substring(0, message.Length - positionSuffix.Length);
        }

        return new SlmlParseException(source, error.LineNumber, column, "Invalid XML. " + message, error);
    }
}
