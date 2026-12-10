using System.Xml;

namespace BUTR.Site.NexusMods.Parsing.ModuleManifests;

/// <summary>Loads an untrusted XML manifest: no DTD, no external resources, bounded nesting.</summary>
internal static class ManifestXml
{
    // XmlNode.InnerText and the manifest walks recurse per level; real SubModule.xml and About.xml nest under ten deep.
    public const int MaxDepth = 64;

    // CheckCharacters off: XmlDocument.LoadXml, used before, accepted control characters too.
    private static readonly XmlReaderSettings Settings = new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        CheckCharacters = false,
    };

    public static XmlDocument Load(string xml)
    {
        using (var reader = XmlReader.Create(new StringReader(xml), Settings))
        {
            while (reader.Read())
            {
                if (reader.Depth > MaxDepth)
                    throw new XmlException($"The document is nested deeper than {MaxDepth} levels.");
            }
        }

        var document = new XmlDocument { XmlResolver = null };
        using (var reader = XmlReader.Create(new StringReader(xml), Settings))
            document.Load(reader);
        return document;
    }
}
