using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using EEP.Controls;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Tabular;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.Foundation;
using Windows.Storage;
using Windows.Storage.Pickers;

namespace EEP;

/// <summary>
/// Okno główne: wstążka z zakładkami i edytor JPK_EWP - "Strona główna" to tabela
/// wierszy, "Dane" to podatnik i nagłówek pliku. Kreski pod zakładkami działają
/// tak jak w Neseser MainView.
/// </summary>
public sealed partial class MainView : UserControl
{
    private static readonly Duration IndicatorDuration = new(TimeSpan.FromMilliseconds(200));

    private readonly RibbonIndicator _selection;
    private readonly RibbonIndicator _hover;

    private FrameworkElement? _selectedTab;
    private FrameworkElement? _hoveredTab;

    // Nazwa ostatnio otwartego/zapisanego pliku - podpowiedź przy zapisie.
    private string _fileName = "JPK_EWP";

    public MainView()
    {
        InitializeComponent();

        WatchRows();
        Doc.Rows.Add(new EwpRow());

        _selection = new RibbonIndicator(SelectionIndicator, SelectionIndicatorTransform);
        _hover = new RibbonIndicator(HoverIndicator, HoverIndicatorTransform);

        foreach (UIElement tab in RibbonTabs.Children)
        {
            WatchPointer(tab);
        }

        // Przy starcie i po przeliczeniu pasek zna już swoje rozmiary, więc kreski
        // stawiamy na miejsce bez animacji.
        RibbonTabs.Loaded += (_, _) => UpdateIndicators(animate: false);
        RibbonTabs.SizeChanged += (_, _) => UpdateIndicators(animate: false);

        // Wersja opisowa (26-1.0.a) z EEP.csproj - liczbowa nie zmieści litery rewizji.
        VersionText.Text = "Wersja " + typeof(MainView).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
    }

    public AppTitleBar TitleBar => TitleBarRow;

    /// <summary>Edytowany plik. Po podmianie <see cref="SetDoc"/> odświeża powiązania.</summary>
    public JpkEwp Doc { get; private set; } = new();

    /// <summary>
    /// Wiersze tabeli w grupach po miesiącu uzyskania przychodu (K_3). Live shaping przenosi wiersz
    /// do innej grupy po zmianie daty. <see cref="SetDoc"/> odczytuje go na nowo przez Bindings.Update.
    /// </summary>
    public TableViewSource RowsByMonth
    {
        get
        {
            // Tożsamość grupy jako tekst - sam obiekt C# jako klucz wywracał TableView (0xc000027b).
            TableViewSource source = TableViewSource.From(Doc.Rows)
                .GroupBy(row => Miesiac((EwpRow)row), key => ((MiesiacEwidencji)key).Nazwa);
            source.IsLiveShaping = true;
            return source;
        }
    }

    private static readonly CultureInfo Pl = new("pl-PL");

    // Jeden obiekt na miesiąc: ten sam klucz trzyma wiersze w jednej grupie, a jego Suma odświeża nagłówek.
    private readonly Dictionary<string, MiesiacEwidencji> _miesiace = [];

    private MiesiacEwidencji Miesiac(EwpRow row)
    {
        string nazwa = JpkEwp.ParseDate(row.DataPrzychodu) is DateOnly d
            ? Pl.TextInfo.ToTitleCase(d.ToString("MMMM yyyy", Pl))
            : "Bez daty przychodu";

        if (!_miesiace.TryGetValue(nazwa, out MiesiacEwidencji? miesiac))
            _miesiace[nazwa] = miesiac = new MiesiacEwidencji(nazwa);

        return miesiac;
    }

    private void SetDoc(JpkEwp doc)
    {
        Doc = doc;
        WatchRows();
        Bindings.Update();
        ShowUrzad();
    }

    /// <summary>Pokazuje urząd z pliku; kod spoza słownika zostaje gołym tekstem do poprawy.</summary>
    private void ShowUrzad() =>
        UrzadBox.Text = UrzedySkarbowe.Find(Doc.KodUrzedu)?.ToString() ?? Doc.KodUrzedu;

    private void UrzadBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        string text = sender.Text.Trim();

        // Do pliku trafia tylko kod ze słownika - inny nie przejdzie schemy.
        Doc.KodUrzedu = Array.Find(UrzedySkarbowe.Wszystkie, u => u.ToString() == text || u.Kod == text)?.Kod ?? "";

        if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput)
        {
            sender.ItemsSource = UrzedySkarbowe.Wszystkie
                .Where(u => u.ToString().Contains(text, StringComparison.OrdinalIgnoreCase))
                .ToArray();
        }
    }

    /// <summary>Sumy pod tabelą idą za każdą zmianą kwoty i liczby wierszy.</summary>
    private void WatchRows()
    {
        Doc.Rows.CollectionChanged += (_, e) =>
        {
            foreach (EwpRow row in e.NewItems ?? Array.Empty<EwpRow>())
                row.PropertyChanged += Row_PropertyChanged;

            UpdateTotals();
        };

        foreach (EwpRow row in Doc.Rows)
            row.PropertyChanged += Row_PropertyChanged;

        UpdateTotals();
    }

    private void Row_PropertyChanged(object? sender, PropertyChangedEventArgs e) => UpdateTotals();

    private void UpdateTotals()
    {
        decimal?[] kwoty = Doc.Rows.Select(r => JpkEwp.ParseKwota(r.Kwota)).ToArray();
        int bad = kwoty.Count(k => k is null);

        SumText.Text = $"{kwoty.Sum() ?? 0:N2} zł";
        TotalsText.Text = $"Wierszy: {Doc.Rows.Count}" + (bad > 0 ? $"     Kwoty do uzupełnienia: {bad}" : "");

        // Sumy w nagłówkach miesięcy. Miesiąc bez wierszy zostaje w słowniku z zerem - jego grupy i tak nie widać.
        foreach (MiesiacEwidencji miesiac in _miesiace.Values)
            miesiac.Suma = 0;

        foreach (EwpRow row in Doc.Rows)
            Miesiac(row).Suma += JpkEwp.ParseKwota(row.Kwota) ?? 0;
    }

    private void OsobaFizyczna_Toggled(object sender, RoutedEventArgs e)
    {
        bool fizyczna = OsobaFizycznaSwitch.IsOn;

        OsobaFizycznaFields.Visibility = fizyczna ? Visibility.Visible : Visibility.Collapsed;
        PelnaNazwaBox.Visibility = fizyczna ? Visibility.Collapsed : Visibility.Visible;
    }

    private async void New_Click(object sender, RoutedEventArgs e)
    {
        if (!await ConfirmDiscardAsync())
            return;

        JpkEwp doc = new();
        doc.Rows.Add(new EwpRow());

        _fileName = "JPK_EWP";
        SetDoc(doc);
    }

    private async void Open_Click(object sender, RoutedEventArgs e)
    {
        if (!await ConfirmDiscardAsync())
            return;

        FileOpenPicker picker = new();
        picker.FileTypeFilter.Add(".xml");
        InitPicker(picker);

        StorageFile? file = await picker.PickSingleFileAsync();
        if (file is null)
            return;

        try
        {
            using Stream stream = await file.OpenStreamForReadAsync();
            SetDoc(JpkEwp.FromXml(XDocument.Load(stream)));
            _fileName = Path.GetFileNameWithoutExtension(file.Name);
        }
        catch (Exception ex)
        {
            await ShowErrorAsync("Nie udało się otworzyć pliku", ErrorText(ex.Message));
        }
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        XDocument xml;

        // Komórka w trakcie edycji jeszcze nie oddała wartości do wiersza.
        if (RowsTable.IsEditing)
            RowsTable.CommitEdit();

        try
        {
            xml = Doc.ToXml(DateTime.Now);
        }
        catch (JpkEwpException ex)
        {
            await ShowErrorAsync("Nie zapisano pliku", ErrorList(ex.Bledy));
            return;
        }

        FileSavePicker picker = new() { SuggestedFileName = _fileName };
        picker.FileTypeChoices.Add("Plik JPK (XML)", [".xml"]);
        InitPicker(picker);

        StorageFile? file = await picker.PickSaveFileAsync();
        if (file is null)
            return;

        try
        {
            using Stream stream = await file.OpenStreamForWriteAsync();
            stream.SetLength(0);

            // UTF-8 bez BOM, jak wymaga broszura MF.
            using (XmlWriter writer = XmlWriter.Create(stream, new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true }))
                xml.Save(writer);

            _fileName = Path.GetFileNameWithoutExtension(file.Name);
        }
        catch (Exception ex)
        {
            await ShowErrorAsync("Nie udało się zapisać pliku", ErrorText(ex.Message));
        }
    }

    private void AddRow_Click(object sender, RoutedEventArgs e)
    {
        EwpRow row = new();
        Doc.Rows.Add(row);

        // Zaznaczony od razu - F2 zaczyna edycję, "Usuń wiersz" działa bez szukania go myszą.
        // Select liczy też nagłówki miesięcy, więc indeks bierzemy z widoku tabeli, nie z Doc.Rows.
        if (_rowsRepeater?.ItemsSourceView?.IndexOf(row) is int i and >= 0)
            RowsTable.Select(i);
    }

    private void DeleteRow_Click(object sender, RoutedEventArgs e)
    {
        if (RowsTable.SelectedItem is EwpRow row)
            Doc.Rows.Remove(row);
    }

    private void RowsTable_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        DeleteRowButton.IsEnabled = RowsTable.SelectedItem is not null;

    /// <summary>
    /// Warstwa nad tabelą: kolumna na każdą kolumnę tabeli z linią po prawej (bez ostatniej -
    /// tam jest ramka), tło komórki „Suma przychodów” z nagłówka i przewijanie w poziomie z wierszami.
    /// </summary>
    private void RowsTable_Loaded(object sender, RoutedEventArgs e)
    {
        if (RowsFooter.ColumnDefinitions.Count > 0)
            return; // Loaded przychodzi przy każdym powrocie do drzewa

        IList<TableViewColumn> columns = RowsTable.Columns;
        for (int i = 0; i < columns.Count; i++)
        {
            columns[i].RegisterPropertyChangedCallback(TableViewColumn.ActualWidthProperty, (_, _) => AlignFooter());
            RowsFooter.ColumnDefinitions.Add(new ColumnDefinition());

            if (i == columns.Count - 1)
                continue;

            Border line = new() { BorderThickness = new Thickness(0, 0, 1, 0) };
            line.SetBinding(Border.BorderBrushProperty, new Binding { Source = GridLine, Path = new PropertyPath("BorderBrush") });
            Grid.SetColumn(line, i);
            Grid.SetRowSpan(line, 2);
            RowsFooter.Children.Add(line);
        }

        Grid.SetColumn(FooterLabelCell, columns.IndexOf(NipColumn));
        Grid.SetColumn(SumText, columns.IndexOf(KwotaColumn));

        if (DataBox.FindPart(RowsTable, "PART_HeaderRow") is { } headerRow)
            FooterLabelCell.SetBinding(Border.BackgroundProperty, new Binding { Source = headerRow, Path = new PropertyPath("Background") });

        // Po każdym przeliczeniu układu: edycja zmienia wysokość wiersza, wiersze dochodzą i znikają, okno się zmienia.
        _rowsRepeater = DataBox.FindPart(RowsTable, "PART_RowsRepeater") as ItemsRepeater;
        EmptyRows.LayoutUpdated += (_, _) =>
        {
            DrawEmptyRows();
            AlignMonthSums();
        };

        if (DataBox.FindPart(RowsTable, "PART_BodyScroller") is ScrollViewer body)
            body.ViewChanging += (_, args) => FooterScroller.ChangeView(args.NextView.HorizontalOffset, null, null, true);

        AlignFooter();
    }

    private ItemsRepeater? _rowsRepeater;
    private double _rowHeight;
    private (double Top, double Step, double Width, double Height) _emptyRowsDrawn;

    /// <summary>
    /// Poziome linie pod ostatnim wierszem, co wysokość zwykłego wiersza - siatka jak z pustych wierszy.
    /// Start to prawdziwy dół ostatniego wiersza, więc wyższy (edytowany) wiersz ich nie rozjeżdża.
    /// Rysuje od nowa tylko wtedy, gdy coś się przesunęło - inaczej LayoutUpdated kręciłby się w kółko.
    /// </summary>
    private void DrawEmptyRows()
    {
        if (_rowsRepeater is not { } rows)
            return;

        // Zwykły wiersz to najniższy, jaki był widać - edytowany bywa wyższy. Zostaje też dla tabeli bez wierszy.
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(rows); i++)
        {
            if (VisualTreeHelper.GetChild(rows, i) is FrameworkElement { ActualHeight: > 0 } row && (_rowHeight <= 0 || row.ActualHeight < _rowHeight))
                _rowHeight = row.ActualHeight;
        }

        int count = rows.ItemsSourceView?.Count ?? 0;
        FrameworkElement? last = count > 0 ? rows.TryGetElement(count - 1) as FrameworkElement : rows;
        double top = last is null || _rowHeight <= 0
            ? double.PositiveInfinity // ostatni wiersz poza ekranem - pod wierszami nie ma pustego miejsca
            : last.TransformToVisual(EmptyRows).TransformPoint(new Point(0, count > 0 ? last.ActualHeight : 0)).Y;

        var drawn = (top, _rowHeight, EmptyRows.ActualWidth, EmptyRows.ActualHeight);
        if (drawn == _emptyRowsDrawn)
            return;
        _emptyRowsDrawn = drawn;

        EmptyRows.Children.Clear();
        double scale = XamlRoot?.RasterizationScale ?? 1;

        // Wbudowana linia wiersza to jego ostatni piksel; ostatnia przed stopką nie może się z nią zlać.
        for (double y = top - 1 + _rowHeight; y < EmptyRows.ActualHeight - 2; y += _rowHeight)
        {
            Border line = new() { Width = EmptyRows.ActualWidth, Height = 1 };
            line.SetBinding(Border.BackgroundProperty, new Binding { Source = GridLine, Path = new PropertyPath("BorderBrush") });
            // Na pełny piksel ekranu (np. przy 125%), inaczej linia się rozmywa i jest jaśniejsza niż w wierszach.
            Canvas.SetTop(line, Math.Round(y * scale) / scale);
            EmptyRows.Children.Add(line);
        }
    }

    // Sumy z nagłówków miesięcy, które tabela ma teraz w drzewie - szablon nagłówka zgłasza je sam.
    private readonly HashSet<FrameworkElement> _monthSums = [];

    // Po przegrupowaniu nowe nagłówki przychodzą już po ostatnim LayoutUpdated - same muszą się wyrównać.
    private void MonthSum_Loaded(object sender, RoutedEventArgs e)
    {
        _monthSums.Add((FrameworkElement)sender);
        AlignMonthSums();
    }

    /// <summary>
    /// Suma miesiąca jak suma w stopce: opis w K_7 (tam, gdzie „Suma przychodów”), kwota w K_8.
    /// Margines liczony od rodzica, nie od samej sumy, więc po jego ustawieniu wynik się nie zmienia
    /// i LayoutUpdated nie kręci się w kółko.
    /// </summary>
    private void AlignMonthSums()
    {
        // Zamiast Unloaded: ten potrafi przyjść już po ponownym Loaded i wyrzucić sumę, która wciąż jest na ekranie.
        _monthSums.RemoveWhere(sum => !sum.IsLoaded);

        double opisX = FooterLabelCell.TransformToVisual(null).TransformPoint(default).X + FooterLabelCell.Padding.Left;
        double kwotaX = SumText.TransformToVisual(null).TransformPoint(default).X;

        foreach (FrameworkElement sum in _monthSums)
        {
            if (VisualTreeHelper.GetParent(sum) is not UIElement parent || sum is not Panel { Children: [FrameworkElement opis, ..] })
                continue;

            double left = Math.Max(0, opisX - parent.TransformToVisual(null).TransformPoint(default).X);
            if (Math.Abs(sum.Margin.Left - left) > 0.5)
                sum.Margin = new Thickness(left, 0, 0, 0);

            // Width zaczyna jako NaN, więc porównanie odwrócone - NaN też ustawia szerokość.
            double width = Math.Max(0, kwotaX - opisX);
            if (!(Math.Abs(opis.Width - width) <= 0.5))
                opis.Width = width;
        }
    }

    /// <summary>Kolumny warstwy na szerokości kolumn tabeli; całość szeroka jak tabela.</summary>
    private void AlignFooter()
    {
        IList<TableViewColumn> columns = RowsTable.Columns;
        for (int i = 0; i < columns.Count; i++)
            RowsFooter.ColumnDefinitions[i].Width = new GridLength(columns[i].ActualWidth);

        RowsFooter.Width = columns.Sum(c => c.ActualWidth);
    }

    // Co wolno wpisać w komórkę: znaki (wnętrze klasy regex, null = wszystko), najwięcej znaków, czy wielkimi literami.
    // Klucz to pole wiersza z Binding kolumny. Daty i stawka mają własne pola edycji.
    private static readonly Dictionary<string, (string? Znaki, int Max, bool Wielkie)> ZasadyKomorek = new()
    {
        [nameof(EwpRow.NrDowodu)] = (null, 256, false),
        [nameof(EwpRow.NrKsef)] = ("0-9A-Za-z-", 36, true),
        [nameof(EwpRow.KodKraju)] = ("A-Za-z", 2, true),
        // Zagraniczne identyfikatory mają litery (np. DE123456789), więc nie tylko cyfry.
        [nameof(EwpRow.NipKontrahenta)] = ("0-9A-Za-z -", 50, true),
        [nameof(EwpRow.Kwota)] = ("0-9,. -", 20, false),
        [nameof(EwpRow.Uwagi)] = (null, 256, false),
    };

    // Kolumna, której komórka właśnie przechodzi w edycję - pole edycji samo tego nie mówi.
    private string? _editedField;

    private void RowsTable_BeginningEdit(object sender, TableViewBeginningEditEventArgs e) =>
        _editedField = (e.Column as TableViewTextColumn)?.Binding is Binding { Path: { } path } ? path.Path : null;

    private void RowsTable_GotFocus(object sender, RoutedEventArgs e)
    {
        // Wbudowane pole edycji komórki tekstowej (każda taka kolumna jest w ZasadyKomorek). Zasady ustawiane
        // za każdym razem, bo tabela może użyć tego samego pola w innej kolumnie.
        if (e.OriginalSource is not TextBox box || _editedField is null || !ZasadyKomorek.TryGetValue(_editedField, out var zasady))
            return;

        (string? znaki, int max, bool wielkie) = zasady;

        FiltrWpisu.SetZnaki(box, znaki);
        FiltrWpisu.SetMax(box, max);
        box.CharacterCasing = wielkie ? CharacterCasing.Upper : CharacterCasing.Normal;
    }

    /// <summary>Pyta, zanim Nowy/Otwórz zastąpi wiersze, w których coś już wpisano.</summary>
    private async Task<bool> ConfirmDiscardAsync()
    {
        if (Doc.Rows.All(r => string.IsNullOrWhiteSpace(r.NrDowodu) && string.IsNullOrWhiteSpace(r.Kwota)))
            return true;

        ContentDialog dialog = new()
        {
            XamlRoot = XamlRoot,
            Title = "Porzucić bieżącą ewidencję?",
            Content = "Wiersze, których nie zapisano do pliku, przepadną.",
            PrimaryButtonText = "Porzuć",
            CloseButtonText = "Anuluj",
            DefaultButton = ContentDialogButton.Close,
        };

        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    /// <summary>Okno błędu: czerwona ikona przy tytule, żeby od razu było widać, że coś się nie udało.</summary>
    private async Task ShowErrorAsync(string title, UIElement content)
    {
        ContentDialog dialog = new()
        {
            XamlRoot = XamlRoot,
            Title = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 12,
                Children =
                {
                    ErrorIcon(24),
                    new TextBlock { Text = title, VerticalAlignment = VerticalAlignment.Center },
                },
            },
            Content = new ScrollViewer { Content = content },
            CloseButtonText = "OK",
            DefaultButton = ContentDialogButton.Close,
        };

        // Tytuł to panel z ikoną - czytnik ekranu nie wyciągnie z niego nazwy okna.
        AutomationProperties.SetName(dialog, title);

        await dialog.ShowAsync();
    }

    private static TextBlock ErrorText(string message) => new() { Text = message, TextWrapping = TextWrapping.Wrap };

    /// <summary>Błędy zapisu pogrupowane w karty według miejsca w programie: dział zakładki Dane albo wiersz tabeli.</summary>
    private static StackPanel ErrorList(IReadOnlyList<BladPola> bledy)
    {
        StackPanel list = new() { Spacing = 8 };
        list.Children.Add(ErrorText($"Popraw {LiczbaBledow(bledy.Count)} i zapisz ponownie."));

        foreach (IGrouping<string, BladPola> grupa in bledy.GroupBy(b => b.Sekcja))
        {
            (string glyph, string gdzie) = grupa.Key switch
            {
                JpkEwp.SekcjaMojeDane => ("", "zakładka Dane"),
                JpkEwp.SekcjaDaneUrzedowe => ("", "zakładka Dane"),
                _ => ("", "Strona główna, tabela"),
            };

            StackPanel card = new() { Spacing = 6 };
            card.Children.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Children =
                {
                    new FontIcon { Glyph = glyph, FontSize = 16 },
                    new TextBlock { Text = grupa.Key, Style = ThemeStyle("BodyStrongTextBlockStyle") },
                    new TextBlock
                    {
                        Text = gdzie,
                        Style = ThemeStyle("CaptionTextBlockStyle"),
                        Foreground = ThemeBrush("TextFillColorSecondaryBrush"),
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                },
            });

            foreach (BladPola blad in grupa)
            {
                TextBlock text = ErrorText("");
                text.Inlines.Add(new Run { Text = blad.Pole, FontWeight = FontWeights.SemiBold });
                text.Inlines.Add(new Run { Text = ": " + blad.Opis });

                FontIcon icon = ErrorIcon(12);
                icon.Margin = new Thickness(2, 4, 0, 0);
                icon.VerticalAlignment = VerticalAlignment.Top;

                Grid line = new() { ColumnSpacing = 10, ColumnDefinitions = { new() { Width = GridLength.Auto }, new() } };
                Grid.SetColumn(text, 1);
                line.Children.Add(icon);
                line.Children.Add(text);
                card.Children.Add(line);
            }

            list.Children.Add(new Border
            {
                Background = ThemeBrush("CardBackgroundFillColorDefaultBrush"),
                BorderBrush = ThemeBrush("CardStrokeColorDefaultBrush"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(12),
                Child = card,
            });
        }

        return list;
    }

    private static FontIcon ErrorIcon(double size) => new()
    {
        Glyph = "",
        FontSize = size,
        Foreground = ThemeBrush("SystemFillColorCriticalBrush"),
    };

    // 1 błąd, 2-4 błędy (ale 12-14 błędów), reszta błędów.
    private static string LiczbaBledow(int n) =>
        n == 1 ? "1 błąd"
        : n % 10 is >= 2 and <= 4 && n % 100 is < 12 or > 14 ? $"{n} błędy"
        : $"{n} błędów";

    private static Brush ThemeBrush(string key) => (Brush)Application.Current.Resources[key];

    private static Style ThemeStyle(string key) => (Style)Application.Current.Resources[key];

    private static void InitPicker(object picker)
    {
#if WINDOWS
        // WinAppSDK bez pakietu MSIX: okno wyboru pliku musi znać okno-rodzica.
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow));
#endif
    }

    private void RibbonTab_Checked(object sender, RoutedEventArgs e)
    {
        _selectedTab = sender as FrameworkElement;

        // Zaznaczenie pierwszej zakładki pada już przy wczytywaniu XAML-a, zanim
        // powstaną kreski - wtedy nie ma jeszcze czego przesuwać.
        if (_hover is null)
            return;

        // Jak ustawienia w Neseser: "Dane" i "Pomoc" nie mają poleceń, więc wstążka znika.
        bool isHome = ReferenceEquals(sender, HomeTab);

        RibbonSurface.Visibility = isHome ? Visibility.Visible : Visibility.Collapsed;
        HomePage.Visibility = isHome ? Visibility.Visible : Visibility.Collapsed;
        DataPage.Visibility = ReferenceEquals(sender, DataTab) ? Visibility.Visible : Visibility.Collapsed;
        HelpPage.Visibility = ReferenceEquals(sender, HelpTab) ? Visibility.Visible : Visibility.Collapsed;

        UpdateIndicators(animate: true);
    }

    private void DataNav_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        // Zaznaczenie pierwszego działu pada już przy wczytywaniu XAML-a, zanim powstaną strony.
        if (UrzedowePage is null)
            return;

        bool urzedowe = ReferenceEquals(args.SelectedItem, UrzedoweItem);

        MojeDanePage.Visibility = urzedowe ? Visibility.Collapsed : Visibility.Visible;
        UrzedowePage.Visibility = urzedowe ? Visibility.Visible : Visibility.Collapsed;
        DataTitle.Text = urzedowe ? "Dane urzędowe" : "Moje dane";
    }

    /// <summary>
    /// Każe zakładce zgłaszać wejście i zejście myszy. Używamy AddHandler,
    /// bo przycisk może uznać te zdarzenia za obsłużone u siebie.
    /// </summary>
    private void WatchPointer(UIElement tab)
    {
        tab.AddHandler(UIElement.PointerEnteredEvent, new PointerEventHandler(Tab_PointerEntered), true);
        tab.AddHandler(UIElement.PointerExitedEvent, new PointerEventHandler(Tab_PointerExited), true);
    }

    private void Tab_PointerEntered(object sender, PointerRoutedEventArgs e)
    {
        _hoveredTab = sender as FrameworkElement;

        UpdateIndicators(animate: true);
    }

    private void Tab_PointerExited(object sender, PointerRoutedEventArgs e)
    {
        // Przy przejściu między zakładkami wejście na nową może wyprzedzić zejście
        // z poprzedniej - wtedy nie mamy czego gasić.
        if (!ReferenceEquals(_hoveredTab, sender))
            return;

        _hoveredTab = null;

        UpdateIndicators(animate: true);
    }

    private void UpdateIndicators(bool animate)
    {
        UpdateSelectionIndicator(animate);
        UpdateHoverIndicator(animate);
    }

    /// <summary>
    /// Kreska wybranej zakładki: długość tekstu, a po najechaniu na tę samą
    /// zakładkę rozciąga się na całą jej szerokość i wraca po zejściu myszy.
    /// </summary>
    private void UpdateSelectionIndicator(bool animate)
    {
        if (_selectedTab is null || _selectedTab.ActualWidth <= 0)
            return;

        (double left, double width) = ReferenceEquals(_hoveredTab, _selectedTab)
            ? FullBounds(_selectedTab)
            : TextBounds(_selectedTab);

        _selection.MoveTo(left, width, opacity: 1, animate);
    }

    /// <summary>
    /// Szara kreska pod najechaną zakładką - długości jej tekstu. Pod wybraną
    /// się nie pokazuje; tam rośnie kreska akcentowa.
    /// </summary>
    private void UpdateHoverIndicator(bool animate)
    {
        FrameworkElement? target = ReferenceEquals(_hoveredTab, _selectedTab) ? null : _hoveredTab;

        if (target is null || target.ActualWidth <= 0)
        {
            // Gasimy w miejscu - kreska nie ma dokąd jechać.
            _hover.MoveTo(_hover.Left, _hover.Width, opacity: 0, animate);
            return;
        }

        (double left, double width) = TextBounds(target);

        // Niewidoczna kreska nie ma po co przejeżdżać przez pół paska.
        if (_hover.Opacity <= 0)
        {
            _hover.MoveTo(left, width, opacity: 0, animate: false);
        }

        _hover.MoveTo(left, width, opacity: 1, animate);
    }

    /// <summary>Miejsce na kreskę o długości samego tekstu zakładki.</summary>
    private (double Left, double Width) TextBounds(FrameworkElement tab)
    {
        Thickness padding = (Thickness)Application.Current.Resources["RibbonTabPadding"];

        return (OffsetOf(tab) + padding.Left,
                Math.Max(0, tab.ActualWidth - padding.Left - padding.Right));
    }

    /// <summary>Miejsce na kreskę sięgającą niemal krawędzi zakładki.</summary>
    private (double Left, double Width) FullBounds(FrameworkElement tab)
    {
        Thickness margin = (Thickness)Application.Current.Resources["RibbonTabHoverIndicatorMargin"];

        return (OffsetOf(tab) + margin.Left,
                Math.Max(0, tab.ActualWidth - margin.Left - margin.Right));
    }

    private double OffsetOf(FrameworkElement tab) =>
        tab.TransformToVisual(TabStrip).TransformPoint(new Point(0, 0)).X;

    /// <summary>
    /// Kreska paska zakładek razem z animacją przejazdu, długości i wygaszania.
    /// </summary>
    private sealed class RibbonIndicator
    {
        private readonly Border _line;
        private readonly TranslateTransform _transform;
        private readonly Storyboard _storyboard = new();
        private readonly DoubleAnimation _slide;
        private readonly DoubleAnimation _resize;
        private readonly DoubleAnimation _fade;

        public RibbonIndicator(Border line, TranslateTransform transform)
        {
            _line = line;
            _transform = transform;

            _slide = Animate(transform, "X");

            // Szerokość rusza układ, więc bez tej zgody animacja nie ruszy z miejsca.
            _resize = Animate(line, "Width", dependent: true);

            _fade = Animate(line, "Opacity");

            _storyboard.Children.Add(_slide);
            _storyboard.Children.Add(_resize);
            _storyboard.Children.Add(_fade);
        }

        public double Left => _transform.X;

        public double Width => _line.Width;

        public double Opacity => _line.Opacity;

        public void MoveTo(double left, double width, double opacity, bool animate)
        {
            // Zatrzymana animacja oddaje właściwości do wartości bazowych, więc
            // najpierw zapisujemy to, co widać teraz - inaczej kreska przerwana
            // w połowie skoczyłaby na początek poprzedniego przejazdu.
            double currentLeft = _transform.X;
            double currentWidth = _line.Width;
            double currentOpacity = _line.Opacity;

            _storyboard.Stop();

            _transform.X = currentLeft;
            _line.Width = currentWidth;
            _line.Opacity = currentOpacity;

            if (!animate)
            {
                _transform.X = left;
                _line.Width = width;
                _line.Opacity = opacity;
                return;
            }

            _slide.To = left;
            _resize.To = width;
            _fade.To = opacity;

            _storyboard.Begin();
        }

        private static DoubleAnimation Animate(DependencyObject target, string property, bool dependent = false)
        {
            DoubleAnimation animation = new()
            {
                Duration = IndicatorDuration,
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                EnableDependentAnimation = dependent
            };

            Storyboard.SetTarget(animation, target);
            Storyboard.SetTargetProperty(animation, property);

            return animation;
        }
    }
}

/// <summary>Miesiąc w tabeli: klucz grupy wierszy i treść jej nagłówka (nazwa i suma przychodu).</summary>
public sealed class MiesiacEwidencji(string nazwa) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public string Nazwa { get; } = nazwa;

    public decimal Suma
    {
        get;
        set
        {
            if (field == value)
                return;

            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SumaText)));
        }
    }

    public string SumaText => $"{Suma:N2} zł";

    // Tekst grupy dla czytników ekranu (KeyText tabeli).
    public override string ToString() => Nazwa;
}

/// <summary>Nagłówek kolumny tabeli: oznaczenie pola ze schemy (K_1 - K_10) i jego nazwa.</summary>
public sealed class NaglowekKolumny
{
    public string Kod { get; set; } = "";

    public string Nazwa { get; set; } = "";

    // Tekst nagłówka dla czytników ekranu i wszędzie tam, gdzie nie ma szablonu.
    public override string ToString() => $"{Kod} {Nazwa}";
}
