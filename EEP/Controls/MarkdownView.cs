using System.Text;
using System.Text.RegularExpressions;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace EEP.Controls;

/// <summary>
/// Renderuje tekst w formacie Markdown na kontrolkach XAML.
/// </summary>
/// <remarks>
/// Przeniesiona z Neseser (Neseser.Client/Controls/MarkdownView) - zamiast dokladac
/// pakiet MarkdownTextBlock. Zakres skladni jest celowo ograniczony do tego, czego
/// uzywa plik pomocy: naglowki, akapity, listy, cytaty, bloki kodu i tabele,
/// a w tekscie pogrubienie, kursywa, kod i odnosniki.
/// </remarks>
public sealed partial class MarkdownView : UserControl
{
    /// <summary>Tresc w formacie Markdown.</summary>
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text),
        typeof(string),
        typeof(MarkdownView),
        new PropertyMetadata(null, (d, _) => ((MarkdownView)d).Render()));

    private const string MonospaceFonts = "Consolas, Menlo, DejaVu Sans Mono, monospace";

    private readonly StackPanel _root = new() { Spacing = 10 };

    /// <summary>Tworzy pusta kontrolke.</summary>
    public MarkdownView()
    {
        Content = _root;
    }

    /// <summary>Tresc w formacie Markdown. Ustawienie przerysowuje kontrolke.</summary>
    public string? Text
    {
        get => (string?)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    private static Brush Brush(string key, Color fallback) =>
        Application.Current.Resources.TryGetValue(key, out object? value) && value is Brush brush
            ? brush
            : new SolidColorBrush(fallback);

    private static Style? StyleOf(string key) =>
        Application.Current.Resources.TryGetValue(key, out object? value) ? value as Style : null;

    private void Render()
    {
        _root.Children.Clear();

        string[] lines = (Text ?? string.Empty).Replace("\r\n", "\n").Split('\n');

        for (int i = 0; i < lines.Length; i++)
        {
            string trimmed = lines[i].TrimStart();

            if (trimmed.Length == 0)
            {
                continue;
            }

            // Blok kodu - wszystko az do zamykajacego plotka bierzemy doslownie.
            if (trimmed.StartsWith("```", StringComparison.Ordinal))
            {
                StringBuilder code = new();

                while (++i < lines.Length && !lines[i].TrimStart().StartsWith("```", StringComparison.Ordinal))
                {
                    code.AppendLine(lines[i]);
                }

                AddCodeBlock(code.ToString().TrimEnd());
                continue;
            }

            Match heading = Regex.Match(trimmed, @"^(#{1,6})\s+(.*)$");

            if (heading.Success)
            {
                AddHeading(heading.Groups[2].Value, heading.Groups[1].Value.Length);
                continue;
            }

            // Tabela: wiersz naglowka, wiersz oddzielajacy, potem dane.
            if (trimmed.StartsWith("|", StringComparison.Ordinal))
            {
                List<string> rows = [];

                while (i < lines.Length && lines[i].TrimStart().StartsWith("|", StringComparison.Ordinal))
                {
                    rows.Add(lines[i].Trim());
                    i++;
                }

                i--;
                AddTable(rows);
                continue;
            }

            if (trimmed.StartsWith(">", StringComparison.Ordinal))
            {
                List<string> quote = [];

                while (i < lines.Length && lines[i].TrimStart().StartsWith(">", StringComparison.Ordinal))
                {
                    quote.Add(lines[i].TrimStart().TrimStart('>').Trim());
                    i++;
                }

                i--;
                AddQuote(string.Join(" ", quote));
                continue;
            }

            if (Regex.IsMatch(trimmed, @"^([-*+]|\d+\.)\s+"))
            {
                List<(string Marker, string Body)> items = [];

                while (i < lines.Length)
                {
                    Match item = Regex.Match(lines[i].TrimStart(), @"^([-*+]|\d+\.)\s+(.*)$");

                    if (!item.Success)
                    {
                        break;
                    }

                    string marker = item.Groups[1].Value.EndsWith(".", StringComparison.Ordinal)
                        ? $"{items.Count + 1}."
                        : "\u2022";

                    items.Add((marker, item.Groups[2].Value));
                    i++;
                }

                i--;
                AddList(items);
                continue;
            }

            // Akapit - laczy kolejne wiersze az do przerwy albo poczatku innego bloku.
            List<string> paragraph = [];

            while (i < lines.Length && lines[i].Trim().Length > 0 && !StartsBlock(lines[i]))
            {
                paragraph.Add(lines[i].Trim());
                i++;
            }

            i--;
            AddParagraph(string.Join(" ", paragraph));
        }
    }

    /// <summary>
    /// Czy wiersz zaczyna nowy blok - akapit konczy sie tuz przed nim.
    /// </summary>
    private static bool StartsBlock(string line)
    {
        string trimmed = line.TrimStart();

        return trimmed.StartsWith("```", StringComparison.Ordinal)
            || trimmed.StartsWith("|", StringComparison.Ordinal)
            || trimmed.StartsWith(">", StringComparison.Ordinal)
            || Regex.IsMatch(trimmed, @"^#{1,6}\s")
            || Regex.IsMatch(trimmed, @"^([-*+]|\d+\.)\s");
    }

    private void AddHeading(string text, int level)
    {
        TextBlock block = new()
        {
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, _root.Children.Count == 0 ? 0 : 8, 0, 0),
            Style = StyleOf(level == 1 ? "SubtitleTextBlockStyle" : "BodyStrongTextBlockStyle")
        };

        if (block.Style is null)
        {
            block.FontWeight = FontWeights.SemiBold;
            block.FontSize = level == 1 ? 20 : 15;
        }

        FillInlines(block.Inlines, text);
        _root.Children.Add(block);
    }

    private void AddParagraph(string text)
    {
        TextBlock block = new() { TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };

        FillInlines(block.Inlines, text);
        _root.Children.Add(block);
    }

    private void AddList(IReadOnlyList<(string Marker, string Body)> items)
    {
        StackPanel list = new() { Spacing = 4, Margin = new Thickness(4, 0, 0, 0) };

        foreach ((string marker, string body) in items)
        {
            Grid row = new();

            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            TextBlock bullet = new()
            {
                Text = marker,
                Margin = new Thickness(0, 0, 8, 0),
                Foreground = Brush("TextFillColorSecondaryBrush", Colors.Gray)
            };

            TextBlock content = new() { TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };

            FillInlines(content.Inlines, body);

            Grid.SetColumn(bullet, 0);
            Grid.SetColumn(content, 1);

            row.Children.Add(bullet);
            row.Children.Add(content);

            list.Children.Add(row);
        }

        _root.Children.Add(list);
    }

    private void AddQuote(string text)
    {
        TextBlock content = new()
        {
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = true,
            Foreground = Brush("TextFillColorSecondaryBrush", Colors.Gray)
        };

        FillInlines(content.Inlines, text);

        _root.Children.Add(new Border
        {
            BorderThickness = new Thickness(3, 0, 0, 0),
            BorderBrush = Brush("AccentFillColorDefaultBrush", Colors.SteelBlue),
            Padding = new Thickness(10, 4, 4, 4),
            Child = content
        });
    }

    private void AddCodeBlock(string code)
    {
        _root.Children.Add(new Border
        {
            Background = Brush("LayerFillColorDefaultBrush", Colors.Transparent),
            BorderBrush = Brush("CardStrokeColorDefaultBrush", Colors.Gray),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(10),
            Child = new ScrollViewer
            {
                HorizontalScrollMode = ScrollMode.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollMode = ScrollMode.Disabled,
                Content = new TextBlock
                {
                    Text = code,
                    FontFamily = new FontFamily(MonospaceFonts),
                    IsTextSelectionEnabled = true
                }
            }
        });
    }

    private void AddTable(IReadOnlyList<string> rows)
    {
        // Wiersz oddzielajacy (|---|---|) niesie tylko wyrownanie kolumn - pomijamy go.
        List<string[]> cells =
        [
            .. rows
                .Where(r => !Regex.IsMatch(r, @"^\|[\s:\-|]+\|$"))
                .Select(r => r.Trim('|').Split('|').Select(c => c.Trim()).ToArray())
        ];

        if (cells.Count == 0)
        {
            return;
        }

        int columns = cells.Max(r => r.Length);

        Grid table = new();

        for (int c = 0; c < columns; c++)
        {
            table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }

        for (int r = 0; r < cells.Count; r++)
        {
            table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            for (int c = 0; c < cells[r].Length; c++)
            {
                TextBlock cell = new()
                {
                    TextWrapping = TextWrapping.Wrap,
                    IsTextSelectionEnabled = true,
                    Margin = new Thickness(8, 6, 8, 6)
                };

                FillInlines(cell.Inlines, cells[r][c]);

                if (r == 0)
                {
                    cell.FontWeight = FontWeights.SemiBold;
                }

                Border box = new()
                {
                    BorderBrush = Brush("CardStrokeColorDefaultBrush", Colors.Gray),
                    // Wspolna krawedz sasiadow ma sie rysowac raz - stad ramka
                    // z lewej i od gory tylko na pierwszej kolumnie i pierwszym wierszu.
                    BorderThickness = new Thickness(c == 0 ? 1 : 0, r == 0 ? 1 : 0, 1, 1),
                    Child = cell
                };

                Grid.SetRow(box, r);
                Grid.SetColumn(box, c);

                table.Children.Add(box);
            }
        }

        // Tabela idzie wprost do kolumny tekstu, bez przewijania w poziomie:
        // kolumny sa gwiazdkowe, wiec przy ograniczonej szerokosci tekst sie zawija.
        // W przewijanym pojemniku dostalyby szerokosc nieskonczona i wychodzilyby
        // poza okno. Bloki kodu maja odwrotnie - tam lamanie wierszy szkodzi.
        _root.Children.Add(table);
    }

    /// <summary>
    /// Rozklada tekst na fragmenty: pogrubienie, kursywe, kod i odnosniki.
    /// </summary>
    private static void FillInlines(InlineCollection inlines, string text)
    {
        const string Pattern =
            @"\*\*(?<bold>[^*]+)\*\*"
            + @"|(?<!\*)\*(?<italic>[^*]+)\*(?!\*)"
            + @"|`(?<code>[^`]+)`"
            + @"|\[(?<label>[^\]]+)\]\((?<url>[^)]+)\)";

        int position = 0;

        foreach (Match match in Regex.Matches(text, Pattern))
        {
            if (match.Index > position)
            {
                inlines.Add(new Run { Text = text[position..match.Index] });
            }

            if (match.Groups["bold"].Success)
            {
                inlines.Add(new Run { Text = match.Groups["bold"].Value, FontWeight = FontWeights.SemiBold });
            }
            else if (match.Groups["italic"].Success)
            {
                inlines.Add(new Run
                {
                    Text = match.Groups["italic"].Value,
                    FontStyle = Windows.UI.Text.FontStyle.Italic
                });
            }
            else if (match.Groups["code"].Success)
            {
                inlines.Add(new Run
                {
                    Text = match.Groups["code"].Value,
                    FontFamily = new FontFamily(MonospaceFonts)
                });
            }
            else
            {
                inlines.Add(Link(match.Groups["label"].Value, match.Groups["url"].Value));
            }

            position = match.Index + match.Length;
        }

        if (position < text.Length)
        {
            inlines.Add(new Run { Text = text[position..] });
        }
    }

    /// <summary>
    /// Buduje odnosnik z pomocy: klikalny dla stron, a dla wszystkiego innego -
    /// sam tekst z widocznym adresem.
    /// </summary>
    /// <remarks>
    /// Klikalne zostaja tylko adresy http i https - te otwiera przegladarka i widac
    /// w niej, dokad sie trafilo. Inne schematy ("file:", "ms-...") zostaja tekstem
    /// z pelnym adresem. Adres jest tez w podpowiedzi, bo sama etykieta nie mowi,
    /// dokad prowadzi.
    /// </remarks>
    /// <param name="label">Tekst odnosnika.</param>
    /// <param name="url">Adres z pliku pomocy.</param>
    private static Inline Link(string label, string url)
    {
        bool isWeb = Uri.TryCreate(url, UriKind.Absolute, out Uri? target)
            && (target.Scheme == Uri.UriSchemeHttp || target.Scheme == Uri.UriSchemeHttps);

        if (!isWeb)
        {
            return new Run { Text = $"{label} ({url})" };
        }

        Hyperlink link = new() { NavigateUri = target };

        link.Inlines.Add(new Run { Text = label });

        ToolTipService.SetToolTip(link, target!.ToString());

        return link;
    }
}
