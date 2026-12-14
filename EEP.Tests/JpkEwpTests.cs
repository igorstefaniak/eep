using System.Runtime.CompilerServices;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;

namespace EEP.Tests;

[TestClass]
public sealed class JpkEwpTests
{
    private static JpkEwp Sample(bool osobaFizyczna)
    {
        JpkEwp doc = new()
        {
            DataOd = "2026-01-01",
            DataDo = "31.12.2026",
            KodUrzedu = "1471",
            OsobaFizyczna = osobaFizyczna,
            Nip = "526-104-08-28",
            Imie = "Jan",
            Nazwisko = "Kowalski",
            DataUrodzenia = "1980-05-10",
            PelnaNazwa = "Jan Kowalski Usługi",
            Email = "jan@example.com",
            KasowyPit = true,
        };

        doc.Rows.Add(new EwpRow { DataWpisu = "2026-01-15", DataPrzychodu = "2026-01-15", NrDowodu = "FV 1/2026", Kwota = "1 234,50" });
        doc.Rows.Add(new EwpRow
        {
            DataWpisu = "2026-02-01", DataPrzychodu = "2026-01-31", NrDowodu = "FV 2/2026",
            NrKsef = "5265877635-20260131-0100001AF629-AF", KodKraju = "pl", NipKontrahenta = "1234567890",
            Kwota = "100", Stawka = "8.5", Uwagi = "test",
        });

        return doc;
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ToXml_IsValidAgainstOfficialSchema_AndRoundTrips(bool osobaFizyczna)
    {
        XDocument xml = Sample(osobaFizyczna).ToXml(new DateTime(2027, 3, 21, 9, 30, 47));

        // Importy etd/kus schema ściąga z crd.gov.pl - test potrzebuje sieci.
        XmlSchemaSet schemas = new() { XmlResolver = new XmlUrlResolver() };
        schemas.Add(JpkEwp.Tns.NamespaceName, SchemaPath());

        List<string> errors = [];
        xml.Validate(schemas, (_, e) => errors.Add(e.Message));
        Assert.AreEqual(0, errors.Count, string.Join("\n", errors));

        XNamespace t = JpkEwp.Tns;
        Assert.AreEqual("1334.50", xml.Root!.Element(t + "EWPCtrl")!.Element(t + "SumaPrzychodow")!.Value);
        Assert.AreEqual("3", xml.Descendants(t + "K_9").First().Value, "domyślna stawka 3%");

        JpkEwp back = JpkEwp.FromXml(XDocument.Parse(xml.ToString()));
        Assert.AreEqual(osobaFizyczna, back.OsobaFizyczna);
        Assert.AreEqual("5261040828", back.Nip);
        Assert.IsTrue(back.KasowyPit);
        Assert.AreEqual(2, back.Rows.Count);
        Assert.AreEqual("2", back.Rows[1].Lp);
        Assert.AreSame(EwpRow.StawkiPodatku[6], back.Rows[1].Stawka);
        Assert.AreEqual("PL", back.Rows[1].KodKraju);
        Assert.AreEqual(xml.ToString(), back.ToXml(new DateTime(2027, 3, 21, 9, 30, 47)).ToString());
    }

    [TestMethod]
    public void ToXml_ReportsEveryBadField()
    {
        JpkEwp doc = Sample(true);
        doc.Nip = "123";
        doc.Rows[0].Kwota = "12,345";
        doc.Rows[1].DataWpisu = "jutro";

        JpkEwpException ex = Assert.ThrowsExactly<JpkEwpException>(() => doc.ToXml(DateTime.Now));

        // Po jednym błędzie na pole, w kolejności pól w programie, z działem do pogrupowania.
        CollectionAssert.AreEqual(
            new[] { ("Moje dane", "NIP"), ("Wiersz 1", "K_8 Kwota przychodu"), ("Wiersz 2", "K_2 Data wpisu") },
            ex.Bledy.Select(b => (b.Sekcja, b.Pole)).ToArray());
        StringAssert.Contains(ex.Bledy[2].Opis, "„jutro” to nie data");
        StringAssert.Contains(ex.Message, "Wiersz 1 - K_8 Kwota przychodu");
    }

    [TestMethod]
    [DataRow("526-104-08-27", "cyfra kontrolna")]
    [DataRow("52610408", "ma 8")]
    public void ToXml_RejectsBadNip(string nip, string expected)
    {
        JpkEwp doc = Sample(true);
        doc.Nip = nip;

        JpkEwpException ex = Assert.ThrowsExactly<JpkEwpException>(() => doc.ToXml(DateTime.Now));

        Assert.AreEqual("NIP", ex.Bledy.Single().Pole);
        StringAssert.Contains(ex.Bledy.Single().Opis, expected);
    }

    [TestMethod]
    public void EwpRow_NotifiesOnlyRealChanges()
    {
        EwpRow row = new();
        List<string?> changed = [];
        row.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        // Ta sama stawka w innej instancji napisu - tak wraca z listy przez WinRT. Nie może nic zgłosić,
        // inaczej lista i powiązanie odbijają ją w nieskończoność.
        row.Stawka = new string("3".AsSpan());
        row.Stawka = "8.5";

        CollectionAssert.AreEqual(new[] { "Stawka", "StawkaProcent" }, changed);
    }

    [TestMethod]
    public void UrzedySkarbowe_LoadsOfficialDictionary()
    {
        Assert.AreEqual(400, UrzedySkarbowe.Wszystkie.Length);
        Assert.AreEqual("URZĄD SKARBOWY W BOLESŁAWCU", UrzedySkarbowe.Find("0202")?.Nazwa);
        Assert.IsNull(UrzedySkarbowe.Find("9999"));
    }

    private static string SchemaPath([CallerFilePath] string here = "") =>
        Path.Combine(Path.GetDirectoryName(here)!, "..", "dokumentacja", "xml", "Schemat_JPK_EWP(4)_v1-0.xsd");
}
