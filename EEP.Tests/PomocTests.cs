namespace EEP.Tests;

[TestClass]
public sealed class PomocTests
{
    private static HelpDocument Pomoc()
    {
        using Stream stream = typeof(PomocTests).Assembly.GetManifestResourceStream("Pomoc.md")!;
        using StreamReader reader = new(stream);
        return HelpDocument.Parse(reader.ReadToEnd());
    }

    [TestMethod]
    public void Rozdzialy_numerowane_z_naglowkow()
    {
        HelpDocument pomoc = Pomoc();

        CollectionAssert.AreEqual(
            new[] { "1 EEP — Witaj!", "2 Strona główna", "3 Dane", "4 Zapis i błędy", "5 Wersja programu", "6 O programie" },
            pomoc.Topics.Select(t => t.Label).ToArray());
        Assert.AreEqual("2.3 Miesiące i sumy", pomoc.Find("2.3")?.Label);
    }

    [TestMethod]
    public void Szukanie_bez_ogonkow_i_wielkosci_liter()
    {
        Assert.IsTrue(Pomoc().Search("WSTAZKA").Any(t => t.Number == "2.1"));
    }
}
