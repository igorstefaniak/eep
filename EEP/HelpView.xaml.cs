using System.Reflection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;

namespace EEP;

/// <summary>
/// Okno pomocy (wzór: Neseser HelpView): po lewej wizytówka programu i spis treści
/// zbudowany z nagłówków Pomoc.md, po prawej wybrany rozdział.
/// </summary>
public sealed partial class HelpView : UserControl
{
    private static Window? _window;

    // Pomoc jedzie w programie, więc w przeciwieństwie do Neseser nie ma czego pobierać ani cache'ować.
    private readonly HelpDocument _document = HelpDocument.Parse(ReadHelp());

    public HelpView()
    {
        InitializeComponent();

        // Wersja opisowa (26-1.0.a) z EEP.csproj - liczbowa nie zmieści litery rewizji.
        VersionText.Text = "Wersja " + typeof(HelpView).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

        TopicsTree.ItemsSource = _document.Topics;

        // Zaznaczenie w drzewie działa dopiero, gdy drzewo zbuduje swoje elementy.
        RootPanel.Loaded += (_, _) =>
        {
            if (_document.Topics.FirstOrDefault() is { } first)
                GoToTopic(first);
        };
    }

    /// <summary>Otwiera okno pomocy albo podnosi to, które już jest.</summary>
    /// <param name="scale">Skala ekranu okna głównego - rozmiar okna podaje się w pikselach fizycznych.</param>
    public static void Show(double scale)
    {
        if (_window is null)
        {
            HelpView view = new();

            _window = new Window { Content = view, Title = "Pomoc - EEP" };
#if WINDOWS
            _window.SystemBackdrop = new MicaBackdrop();
#endif
            _window.AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "logo.ico"));
            _window.AppWindow.Resize(new SizeInt32((int)(960 * scale), (int)(640 * scale)));
            view.TitleBarRow.Attach(_window);
            _window.Closed += (_, _) => _window = null;
        }

        _window.Activate();
    }

    internal static string ReadHelp()
    {
        using Stream stream = typeof(HelpView).Assembly.GetManifestResourceStream("Pomoc.md")!;
        using StreamReader reader = new(stream);
        return reader.ReadToEnd();
    }

    private void ShowTopic(HelpTopic? topic)
    {
        if (topic is null)
            return;

        TopicTitle.Text = topic.Label;
        TopicBody.Text = topic.Body;
    }

    private void TopicsTree_SelectionChanged(TreeView sender, TreeViewSelectionChangedEventArgs args) =>
        // Z argumentów, a nie z SelectedItem: przy rozdziale z podrozdziałami zaznaczenie bywa jeszcze nieprzepisane.
        ShowTopic(args.AddedItems.OfType<HelpTopic>().FirstOrDefault() ?? sender.SelectedItem as HelpTopic);

    // Rozdział z podrozdziałami reaguje na kliknięcie rozwijaniem, a nie zaznaczeniem - bez tego nie dałoby się go otworzyć.
    private void TopicsTree_ItemInvoked(TreeView sender, TreeViewItemInvokedEventArgs args)
    {
        if (args.InvokedItem is HelpTopic topic)
            GoToTopic(topic);
    }

    private void SearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput)
            sender.ItemsSource = _document.Search(sender.Text);
    }

    private void SearchBox_SuggestionChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args)
    {
        if (args.SelectedItem is HelpTopic topic)
            GoToTopic(topic);
    }

    /// <summary>Zatwierdzenie szukania - przechodzimy do pierwszego rozdziału z trafieniem.</summary>
    private void SearchBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        if (args.ChosenSuggestion is HelpTopic chosen)
        {
            GoToTopic(chosen);
            return;
        }

        string query = args.QueryText;
        IReadOnlyList<HelpTopic> matches = _document.Search(query);

        SearchStatus.Text = matches.Count switch
        {
            0 => $"Brak wyników dla „{query}”.",
            1 => $"Jeden rozdział z „{query}”.",
            _ => $"Rozdziały z „{query}”: {matches.Count}. Pokazuję pierwszy — resztę wybierzesz z listy podpowiedzi."
        };
        SearchStatus.Visibility = Visibility.Visible;

        if (matches.Count > 0)
            GoToTopic(matches[0], keepStatus: true);
    }

    private void GoToTopic(HelpTopic topic, bool keepStatus = false)
    {
        if (!keepStatus)
            SearchStatus.Visibility = Visibility.Collapsed;

        ShowTopic(topic);
        TopicsTree.SelectedItem = topic;
    }
}
