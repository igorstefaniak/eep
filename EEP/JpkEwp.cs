using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace EEP;

/// <summary>
/// Plik JPK_EWP (4), schema 1-0 (dokumentacja/xml/Schemat_JPK_EWP(4)_v1-0.xsd).
/// Pola trzymamy jako tekst wpisany przez użytkownika; sprawdza je dopiero <see cref="ToXml"/>.
/// </summary>
public sealed class JpkEwp
{
    public static readonly XNamespace Tns = "http://jpk.mf.gov.pl/wzor/2024/10/30/10301/";
    public static readonly XNamespace Etd = "http://crd.gov.pl/xml/schematy/dziedzinowe/mf/2022/01/05/eD/DefinicjeTypy/";

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    // Wzorce wprost ze schemy (etd:TNrNIP, tns:TNumerKSeF).
    private static readonly Regex NipRegex = new(@"^[1-9]((\d[1-9])|([1-9]\d))\d{7}$");
    private static readonly Regex KsefRegex = new(@"^([1-9]((\d[1-9])|([1-9]\d))\d{7}|M\d{9}|[A-Z]{3}\d{7})-(20[2-9][0-9]|2[1-9][0-9]{2}|[3-9][0-9]{3})(0[1-9]|1[0-2])(0[1-9]|[1-2][0-9]|3[0-1])-([0-9A-F]{6})-?([0-9A-F]{6})-([0-9A-F]{2})$");

    public JpkEwp()
    {
        // Lp. (K_1) zawsze idzie po kolei - przeliczamy po każdym dodaniu i usunięciu.
        Rows.CollectionChanged += (_, _) =>
        {
            for (int i = 0; i < Rows.Count; i++)
                Rows[i].Lp = (i + 1).ToString(Inv);
        };
    }

    /// <summary>0 - na żądanie, 1 - złożenie po raz pierwszy, 2 - korekta.</summary>
    public int CelZlozenia { get; set; } = 1;
    public string DataOd { get; set; } = $"{DateTime.Today.Year}-01-01";
    public string DataDo { get; set; } = $"{DateTime.Today.Year}-12-31";
    public string KodUrzedu { get; set; } = "";

    public bool OsobaFizyczna { get; set; } = true;
    public string Nip { get; set; } = "";
    public string Imie { get; set; } = "";
    public string Nazwisko { get; set; } = "";
    public string DataUrodzenia { get; set; } = "";
    public string PelnaNazwa { get; set; } = "";
    public string Email { get; set; } = "";
    public string Telefon { get; set; } = "";
    public bool KasowyPit { get; set; }

    public ObservableCollection<EwpRow> Rows { get; } = new();

    public const string SekcjaMojeDane = "Moje dane";
    public const string SekcjaDaneUrzedowe = "Dane urzędowe";
    public const string SekcjaEwidencja = "Ewidencja";

    private const string Wymagane = "pole jest puste";

    /// <summary>
    /// Buduje XML zgodny ze schemą. Zbiera wszystkie błędy naraz i rzuca
    /// <see cref="JpkEwpException"/> z ich listą.
    /// </summary>
    public XDocument ToXml(DateTime created)
    {
        List<BladPola> errors = [];

        // Gdzie w programie leży sprawdzane pole: dział zakładki Dane albo wiersz tabeli.
        string sekcja = SekcjaMojeDane;

        string Fail(string field, string problem)
        {
            errors.Add(new BladPola(sekcja, field, problem));
            return "";
        }

        string Text(string value, string field, int max)
        {
            string t = Collapse(value);
            return t.Length == 0 ? Fail(field, Wymagane)
                 : t.Length > max ? Fail(field, $"za długie – najwyżej {max} znaków, jest {t.Length}")
                 : t;
        }

        string Date(string value, string field) =>
            ParseDate(value)?.ToString("yyyy-MM-dd", Inv)
            ?? Fail(field, string.IsNullOrWhiteSpace(value) ? Wymagane : $"„{value.Trim()}” to nie data – wpisz RRRR-MM-DD lub DD.MM.RRRR");

        string? Optional(string value, Func<string, string> check) =>
            string.IsNullOrWhiteSpace(value) ? null : check(value);

        string nip = Digits(Nip) is var cyfry && NipRegex.IsMatch(cyfry) && NipCyfraKontrolnaOk(cyfry) ? cyfry
                   : Fail("NIP", string.IsNullOrWhiteSpace(Nip) ? Wymagane
                               : NipRegex.IsMatch(cyfry) ? "nieprawidłowy NIP – nie zgadza się cyfra kontrolna, sprawdź, czy nie ma literówki"
                               : $"nieprawidłowy NIP – musi mieć 10 cyfr, ma {cyfry.Length}");

        string? email = Optional(Email, v => v.Trim() is { Length: >= 3 and <= 255 } t && t.Contains('@') ? t : Fail("E-mail", "nieprawidłowy adres – brakuje @"));
        string? telefon = Optional(Telefon, v => Text(v, "Telefon", 16));

        // Dane osoby fizycznej pochodzą z typu etd, więc mają przestrzeń etd; e-mail i telefon - tns.
        XElement osoba = OsobaFizyczna
            ? new XElement(Tns + "OsobaFizyczna",
                new XElement(Etd + "NIP", nip),
                new XElement(Etd + "ImiePierwsze", Text(Imie, "Imię", 30)),
                new XElement(Etd + "Nazwisko", Text(Nazwisko, "Nazwisko", 81)),
                new XElement(Etd + "DataUrodzenia", Date(DataUrodzenia, "Data urodzenia")),
                OptionalElement(Tns + "Email", email),
                OptionalElement(Tns + "Telefon", telefon))
            : new XElement(Tns + "OsobaNiefizyczna",
                new XElement(Tns + "NIP", nip),
                new XElement(Tns + "PelnaNazwa", Text(PelnaNazwa, "Pełna nazwa", 240)),
                OptionalElement(Tns + "Email", email),
                OptionalElement(Tns + "Telefon", telefon));

        XElement podmiot = new(Tns + "Podmiot1",
            new XAttribute("rola", "Podatnik"),
            osoba,
            KasowyPit ? new XElement(Tns + "Kasowy_PIT", 1) : null);

        sekcja = SekcjaDaneUrzedowe;

        string kod = KodUrzedu.Trim();
        if (!Regex.IsMatch(kod, @"^\d{4}$"))
            Fail("Urząd skarbowy", "nie wybrano urzędu – wpisz miasto lub kod i wybierz urząd z listy");

        XElement naglowek = new(Tns + "Naglowek",
            new XElement(Tns + "KodFormularza",
                new XAttribute("kodSystemowy", "JPK_EWP (4)"),
                new XAttribute("wersjaSchemy", "1-0"),
                "JPK_EWP"),
            new XElement(Tns + "WariantFormularza", 4),
            new XElement(Tns + "CelZlozenia", CelZlozenia is >= 0 and <= 2 ? CelZlozenia : 1),
            new XElement(Tns + "DataWytworzeniaJPK", created.ToString("yyyy-MM-dd'T'HH:mm:ss", Inv)),
            new XElement(Tns + "DataOd", Date(DataOd, "Okres od")),
            new XElement(Tns + "DataDo", Date(DataDo, "Okres do")),
            new XElement(Tns + "KodUrzedu", kod));

        if (Rows.Count == 0)
        {
            sekcja = SekcjaEwidencja;
            Fail("Wiersze", "ewidencja jest pusta – dodaj co najmniej jeden wiersz");
        }

        decimal suma = 0;
        List<XElement> wiersze = [];

        string Kwota(string value)
        {
            if (ParseKwota(value) is not decimal k)
                return Fail("K_8 Kwota przychodu", string.IsNullOrWhiteSpace(value) ? Wymagane : $"„{value.Trim()}” to nie kwota – wpisz liczbę z najwyżej 2 miejscami po przecinku, np. 1234,50");

            suma += k;
            return FormatKwota(k);
        }

        for (int i = 0; i < Rows.Count; i++)
        {
            EwpRow r = Rows[i];
            sekcja = $"Wiersz {i + 1}";

            // Pola sprawdzane po kolei jak kolumny; nazwy z kodem kolumny, jak w nagłówku tabeli.
            wiersze.Add(new XElement(Tns + "EWPWiersz",
                new XElement(Tns + "K_1", i + 1),
                new XElement(Tns + "K_2", Date(r.DataWpisu, "K_2 Data wpisu")),
                new XElement(Tns + "K_3", Date(r.DataPrzychodu, "K_3 Data uzyskania przychodu")),
                new XElement(Tns + "K_4", Text(r.NrDowodu, "K_4 Numer dowodu", 256)),
                OptionalElement(Tns + "K_5", Optional(r.NrKsef, v => KsefRegex.IsMatch(v.Trim()) ? v.Trim() : Fail("K_5 Numer KSeF", "nieprawidłowy numer KSeF – sprawdź, czy przepisano go w całości"))),
                OptionalElement(Tns + "K_6", Optional(r.KodKraju, v => Regex.IsMatch(v.Trim(), "^[A-Za-z]{2}$") ? v.Trim().ToUpperInvariant() : Fail("K_6 Kod kraju", "wpisz dwuliterowy kod kraju, np. PL, DE"))),
                OptionalElement(Tns + "K_7", Optional(r.NipKontrahenta, v => Text(v, "K_7 NIP kontrahenta", 50))),
                new XElement(Tns + "K_8", Kwota(r.Kwota)),
                new XElement(Tns + "K_9", Array.IndexOf(EwpRow.StawkiPodatku, r.Stawka) >= 0 ? r.Stawka : Fail("K_9 Stawka", "stawki nie ma w schemie – wybierz ją z listy")),
                OptionalElement(Tns + "K_10", Optional(r.Uwagi, v => Text(v, "K_10 Uwagi", 256)))));
        }

        if (errors.Count > 0)
            throw new JpkEwpException(errors);

        return new XDocument(
            new XDeclaration("1.0", "UTF-8", null),
            new XElement(Tns + "JPK",
                new XAttribute(XNamespace.Xmlns + "tns", Tns),
                new XAttribute(XNamespace.Xmlns + "etd", Etd),
                naglowek,
                podmiot,
                wiersze,
                new XElement(Tns + "EWPCtrl",
                    new XElement(Tns + "LiczbaWierszy", Rows.Count),
                    new XElement(Tns + "SumaPrzychodow", FormatKwota(suma)))));
    }

    /// <summary>Wczytuje JPK_EWP. Elementy szukamy po nazwie lokalnej - tns i etd naraz.</summary>
    public static JpkEwp FromXml(XDocument xml)
    {
        XElement? jpk = xml.Root;
        XElement? naglowek = Child(jpk, "Naglowek");

        if (jpk?.Name.LocalName != "JPK" || Value(naglowek, "KodFormularza") != "JPK_EWP")
            throw new FormatException("To nie jest plik JPK_EWP.");

        XElement? podmiot = Child(jpk, "Podmiot1");
        XElement? osoba = Child(podmiot, "OsobaFizyczna") ?? Child(podmiot, "OsobaNiefizyczna");

        JpkEwp doc = new()
        {
            CelZlozenia = int.TryParse(Value(naglowek, "CelZlozenia"), out int cel) ? cel : 1,
            DataOd = Value(naglowek, "DataOd"),
            DataDo = Value(naglowek, "DataDo"),
            KodUrzedu = Value(naglowek, "KodUrzedu"),
            OsobaFizyczna = osoba?.Name.LocalName != "OsobaNiefizyczna",
            Nip = Value(osoba, "NIP"),
            Imie = Value(osoba, "ImiePierwsze"),
            Nazwisko = Value(osoba, "Nazwisko"),
            DataUrodzenia = Value(osoba, "DataUrodzenia"),
            PelnaNazwa = Value(osoba, "PelnaNazwa"),
            Email = Value(osoba, "Email"),
            Telefon = Value(osoba, "Telefon"),
            KasowyPit = Value(podmiot, "Kasowy_PIT") == "1",
        };

        foreach (XElement w in jpk.Elements().Where(e => e.Name.LocalName == "EWPWiersz"))
        {
            string stawka = Value(w, "K_9");

            doc.Rows.Add(new EwpRow
            {
                DataWpisu = Value(w, "K_2"),
                DataPrzychodu = Value(w, "K_3"),
                NrDowodu = Value(w, "K_4"),
                NrKsef = Value(w, "K_5"),
                KodKraju = Value(w, "K_6"),
                NipKontrahenta = Value(w, "K_7"),
                Kwota = Value(w, "K_8"),
                // Ta sama instancja co na liście - inaczej ComboBox jej nie zaznaczy.
                // Stawki spoza listy zostają, żeby zapis je zgłosił, a nie po cichu zmienił.
                Stawka = Array.Find(EwpRow.StawkiPodatku, s => s == stawka) ?? stawka,
                Uwagi = Value(w, "K_10"),
            });
        }

        return doc;
    }

    /// <summary>Kwota jak w schemie (TKwotowy); przyjmuje też przecinek i spacje tysięcy.</summary>
    public static decimal? ParseKwota(string text)
    {
        string t = Regex.Replace(text, @"\s", "").Replace(',', '.');

        return decimal.TryParse(t, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, Inv, out decimal v)
               && decimal.Round(v, 2) == v
               && Math.Abs(v) < 1e16m
            ? v
            : null;
    }

    public static string FormatKwota(decimal value) => value.ToString("0.00", Inv);

    // Ostatnia cyfra NIP = suma pierwszych dziewięciu z wagami 6,5,7,2,3,4,5,6,7 modulo 11 (wynik 10 nigdy nie pasuje).
    private static bool NipCyfraKontrolnaOk(string nip)
    {
        int[] wagi = [6, 5, 7, 2, 3, 4, 5, 6, 7];
        int suma = 0;

        for (int i = 0; i < 9; i++)
            suma += (nip[i] - '0') * wagi[i];

        return suma % 11 == nip[9] - '0';
    }

    /// <summary>Data RRRR-MM-DD albo DD.MM.RRRR; tak samo czyta ją pole daty w programie.</summary>
    public static DateOnly? ParseDate(string text) =>
        DateOnly.TryParseExact(text.Trim(), ["yyyy-MM-dd", "d.M.yyyy"], Inv, DateTimeStyles.None, out DateOnly d)
        && d.Year is >= 1900 and <= 2050
            ? d
            : null;

    private static string Collapse(string text) => Regex.Replace(text.Trim(), @"\s+", " ");

    private static string Digits(string text) => Regex.Replace(text, @"[\s-]", "");

    private static XElement? OptionalElement(XName name, string? value) =>
        value is null ? null : new XElement(name, value);

    private static XElement? Child(XElement? parent, string name) =>
        parent?.Elements().FirstOrDefault(e => e.Name.LocalName == name);

    private static string Value(XElement? parent, string name) => Child(parent, name)?.Value.Trim() ?? "";
}

/// <summary>Błąd jednego pola: gdzie w programie leży (dział zakładki Dane albo "Wiersz N"), które to pole i co jest nie tak.</summary>
public sealed record BladPola(string Sekcja, string Pole, string Opis)
{
    public override string ToString() => $"{Sekcja} - {Pole}: {Opis}.";
}

/// <summary>Dane nie przejdą schemy. Niesie wszystkie błędy naraz, w kolejności pól w programie.</summary>
public sealed class JpkEwpException(IReadOnlyList<BladPola> bledy) : FormatException(string.Join("\n", bledy))
{
    public IReadOnlyList<BladPola> Bledy { get; } = bledy;
}

/// <summary>Wiersz ewidencji (EWPWiersz, kolumny K_1 - K_10).</summary>
public sealed class EwpRow : INotifyPropertyChanged
{
    public static readonly string[] StawkiPodatku = ["17", "15", "14", "12.5", "12", "10", "8.5", "5.5", "3"];

    // Każda zmiana idzie do PropertyChanged - komórka TableView pokazuje wartość po edycji, a sumy się przeliczają.
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Dla x:Bind w szablonie komórki stawki.</summary>
    public string[] Stawki => StawkiPodatku;

    public string Lp { get; set => Set(ref field, value); } = "";
    public string DataWpisu { get; set => Set(ref field, value); } = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    public string DataPrzychodu { get; set => Set(ref field, value); } = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    public string NrDowodu { get; set => Set(ref field, value); } = "";
    public string NrKsef { get; set => Set(ref field, value); } = "";
    public string KodKraju { get; set => Set(ref field, value); } = "";
    public string NipKontrahenta { get; set => Set(ref field, value); } = "";
    public string Kwota { get; set => Set(ref field, value); } = "";

    // Domyślnie 3%. Literał "3" to ta sama (internowana) instancja co w StawkiPodatku.
    public string? Stawka
    {
        get;
        set
        {
            if (Set(ref field, value))
                OnChanged(nameof(StawkaProcent));
        }
    } = "3";

    // Tylko do wyświetlania w tabeli; do XML idzie sama liczba, bo tak chce schema.
    public string StawkaProcent => Stawka is null ? "" : Stawka + "%";

    public string Uwagi { get; set => Set(ref field, value); } = "";

    // Zmianę zgłaszamy tylko, gdy wartość naprawdę jest inna. Inaczej lista stawek i x:Bind TwoWay
    // odbijały sobie tę samą stawkę w nieskończoność i program padał (StackOverflowException).
    private bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;

        field = value;
        OnChanged(name);
        return true;
    }

    private void OnChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
