using System.Xml.Linq;

namespace EEP;

/// <summary>
/// Słownik urzędów skarbowych MF (Data/KodyUrzedowSkarbowych_v8-0E.xsd) - ten sam,
/// który importuje schema JPK_EWP, więc kod z tej listy zawsze przejdzie walidację.
/// </summary>
public static class UrzedySkarbowe
{
    public static readonly UrzadSkarbowy[] Wszystkie = Load();

    private static UrzadSkarbowy[] Load()
    {
        XNamespace xsd = "http://www.w3.org/2001/XMLSchema";

        using Stream stream = typeof(UrzedySkarbowe).Assembly.GetManifestResourceStream("KodyUrzedowSkarbowych.xsd")!;

        return XDocument.Load(stream)
            .Descendants(xsd + "enumeration")
            .Select(e => new UrzadSkarbowy((string)e.Attribute("value")!, e.Descendants(xsd + "documentation").First().Value.Trim()))
            .ToArray();
    }

    public static UrzadSkarbowy? Find(string kod) => Array.Find(Wszystkie, u => u.Kod == kod);
}

public sealed record UrzadSkarbowy(string Kod, string Nazwa)
{
    public override string ToString() => $"{Kod} - {Nazwa}";
}
