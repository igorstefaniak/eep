using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace EEP;

/// <summary>
/// Szukanie tekstu tak, jak szuka czlowiek: bez ogladania sie na wielkosc liter
/// i na ogonki. Dzieki temu "wstazka" znajduje "wstążkę".
/// </summary>
public static class TextSearch
{
    private const CompareOptions Options = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;

    /// <summary>Czy tekst zawiera szukana fraze.</summary>
    public static bool Contains(string source, string value) =>
        IndexOf(source, value, 0, out _) >= 0;

    /// <summary>
    /// Znajduje fraze od wskazanego miejsca.
    /// </summary>
    /// <param name="source">Przeszukiwany tekst.</param>
    /// <param name="value">Szukana fraza.</param>
    /// <param name="start">Od ktorego znaku szukac.</param>
    /// <param name="length">Dlugosc dopasowania - moze sie roznic od dlugosci frazy,
    /// bo porownanie pomija ogonki.</param>
    /// <returns>Pozycja dopasowania albo -1.</returns>
    public static int IndexOf(string source, string value, int start, out int length)
    {
        length = 0;

        if (value.Length == 0 || start >= source.Length)
            return -1;

        // Porownanie niezmienne, a nie polskie: w polskim porzadku "ą" jest osobna
        // litera, wiec pomijanie ogonkow nic by nie dalo i "wstazka" nie znalazloby
        // "wstążki". Tu chodzi o wygode szukania, nie o kolejnosc alfabetyczna.
        CompareInfo compare = CultureInfo.InvariantCulture.CompareInfo;

        int index = compare.IndexOf(source.AsSpan(start), value.AsSpan(), Options, out length);

        return index < 0 ? -1 : index + start;
    }
}

/// <summary>
/// Jeden rozdzial pomocy - numer, tytul, tresc w Markdown i rozdzialy podrzedne.
/// </summary>
public sealed class HelpTopic
{
    internal HelpTopic(string number, string title)
    {
        Number = number;
        Title = title;
    }

    /// <summary>Numer rozdzialu, np. "1.1.2" - liczony z ukladu naglowkow.</summary>
    public string Number { get; }

    /// <summary>Tytul wziety z naglowka.</summary>
    public string Title { get; }

    /// <summary>Podpis w drzewie: numer i tytul razem.</summary>
    public string Label => $"{Number} {Title}";

    /// <summary>Tresc rozdzialu w Markdown - bez wlasnego naglowka i bez podrozdzialow.</summary>
    public string Body { get; internal set; } = string.Empty;

    /// <summary>Rozdzialy podrzedne.</summary>
    public IReadOnlyList<HelpTopic> Children => Nested;

    internal List<HelpTopic> Nested { get; } = [];
}

/// <summary>
/// Pomoc wczytana z pliku Markdown: drzewo rozdzialow zbudowane z naglowkow.
/// </summary>
/// <remarks>
/// Poziom naglowka wyznacza miejsce w drzewie: <c>#</c> to rozdzial, <c>##</c>
/// podrozdzial i tak dalej. Numeracja liczy sie z kolejnosci, wiec dopisanie
/// rozdzialu w srodku pliku nie wymaga poprawiania numerow ponizej.
/// </remarks>
public sealed class HelpDocument
{
    private HelpDocument(IReadOnlyList<HelpTopic> topics) => Topics = topics;

    /// <summary>Pusta pomoc - gdy nie ma czego pokazac.</summary>
    public static HelpDocument Empty { get; } = new([]);

    /// <summary>Rozdzialy najwyzszego poziomu.</summary>
    public IReadOnlyList<HelpTopic> Topics { get; }

    /// <summary>Czy jest w niej cokolwiek.</summary>
    public bool HasTopics => Topics.Count > 0;

    /// <summary>Wszystkie rozdzialy po kolei, razem z podrozdzialami.</summary>
    public IEnumerable<HelpTopic> All => Flatten(Topics);

    /// <summary>
    /// Rozdzialy, w ktorych wystepuje szukana fraza - w tytule albo w tresci.
    /// Kolejnosc jest taka jak w spisie tresci, wiec pierwszy wynik jest tym
    /// najwyzej w drzewie.
    /// </summary>
    /// <param name="query">Szukana fraza.</param>
    public IReadOnlyList<HelpTopic> Search(string query)
    {
        string text = query.Trim();

        if (text.Length == 0)
            return [];

        return [.. All.Where(topic => TextSearch.Contains(topic.Title, text)
                                      || TextSearch.Contains(topic.Body, text))];
    }

    /// <summary>
    /// Znajduje rozdzial po numerze - stad wiadomo, gdzie wrocic po odswiezeniu tresci.
    /// </summary>
    /// <param name="number">Numer rozdzialu, np. "1.1".</param>
    public HelpTopic? Find(string? number) =>
        number is null ? null : All.FirstOrDefault(topic => topic.Number == number);

    /// <summary>
    /// Buduje drzewo rozdzialow z pliku Markdown.
    /// </summary>
    /// <param name="markdown">Cala tresc pliku.</param>
    public static HelpDocument Parse(string markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
            return Empty;

        List<HelpTopic> roots = [];

        // Sciezka od korzenia do biezacego rozdzialu - stad wiadomo, komu przypisac
        // kolejny naglowek i jaki numer mu nadac.
        List<(int Level, HelpTopic Topic)> path = [];

        StringBuilder body = new();
        HelpTopic? current = null;
        bool inFence = false;

        foreach (string line in markdown.ReplaceLineEndings("\n").Split('\n'))
        {
            // W bloku kodu krzyzyk jest znakiem tresci, a nie naglowkiem.
            if (line.AsSpan().TrimStart().StartsWith("```") || line.AsSpan().TrimStart().StartsWith("~~~"))
            {
                inFence = !inFence;
            }

            if (!inFence && TryReadHeading(line, out int level, out string title))
            {
                Close(current, body);

                while (path.Count > 0 && path[^1].Level >= level)
                {
                    path.RemoveAt(path.Count - 1);
                }

                HelpTopic? parent = path.Count > 0 ? path[^1].Topic : null;
                List<HelpTopic> siblings = parent?.Nested ?? roots;

                string number = parent is null
                    ? $"{siblings.Count + 1}"
                    : $"{parent.Number}.{siblings.Count + 1}";

                current = new HelpTopic(number, title);

                siblings.Add(current);
                path.Add((level, current));

                continue;
            }

            // Tekst przed pierwszym naglowkiem dopisujemy do pierwszego rozdzialu,
            // zeby nic z pliku nie przepadlo po cichu.
            body.AppendLine(line);
        }

        Close(current, body);

        if (roots.Count == 0)
            return Empty;

        if (current is null && body.Length > 0)
        {
            roots[0].Body = body.ToString().Trim();
        }

        return new HelpDocument(roots);
    }

    private static void Close(HelpTopic? topic, StringBuilder body)
    {
        if (topic is not null)
        {
            topic.Body = body.ToString().Trim();
        }

        body.Clear();
    }

    /// <summary>
    /// Rozpoznaje naglowek w stylu ATX: od jednego do szesciu krzyzykow, spacja, tytul.
    /// </summary>
    private static bool TryReadHeading(string line, out int level, out string title)
    {
        level = 0;
        title = string.Empty;

        ReadOnlySpan<char> span = line.AsSpan().TrimStart();

        while (level < span.Length && span[level] == '#')
        {
            level++;
        }

        if (level is 0 or > 6 || level >= span.Length || span[level] is not (' ' or '\t'))
        {
            level = 0;
            return false;
        }

        title = span[level..].Trim().TrimEnd('#').Trim().ToString();

        return title.Length > 0;
    }

    private static IEnumerable<HelpTopic> Flatten(IEnumerable<HelpTopic> topics)
    {
        foreach (HelpTopic topic in topics)
        {
            yield return topic;

            foreach (HelpTopic child in Flatten(topic.Children))
            {
                yield return child;
            }
        }
    }
}
