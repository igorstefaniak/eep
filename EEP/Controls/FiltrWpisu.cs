using System.Text.RegularExpressions;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace EEP.Controls;

/// <summary>
/// Przepuszcza do pola tekstowego tylko dozwolone znaki: niedozwolone wypadają od razu,
/// także z wklejonego tekstu. W XAML: controls:FiltrWpisu.Znaki="0-9" (wnętrze klasy znaków regex)
/// i controls:FiltrWpisu.Max="10".
/// </summary>
public static class FiltrWpisu
{
    public static readonly DependencyProperty ZnakiProperty = DependencyProperty.RegisterAttached(
        "Znaki", typeof(string), typeof(FiltrWpisu), new PropertyMetadata(null, Podepnij));

    // Zamiast TextBox.MaxLength: ono ucina wklejany tekst, zanim filtr usunie z niego zbędne znaki
    // (np. "NIP: 526-104-08-28" straciłby końcówkę). Tu limit liczy się po odfiltrowaniu.
    public static readonly DependencyProperty MaxProperty = DependencyProperty.RegisterAttached(
        "Max", typeof(int), typeof(FiltrWpisu), new PropertyMetadata(0, Podepnij));

    public static string? GetZnaki(DependencyObject o) => (string?)o.GetValue(ZnakiProperty);

    public static void SetZnaki(DependencyObject o, string? value) => o.SetValue(ZnakiProperty, value);

    public static int GetMax(DependencyObject o) => (int)o.GetValue(MaxProperty);

    public static void SetMax(DependencyObject o, int value) => o.SetValue(MaxProperty, value);

    // Odpięcie przed podpięciem: pole tabeli dostaje zasady przy każdej edycji.
    private static void Podepnij(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TextBox box)
        {
            box.TextChanging -= Filtruj;
            box.TextChanging += Filtruj;
        }
    }

    private static void Filtruj(TextBox box, TextBoxTextChangingEventArgs e)
    {
        if (!e.IsContentChanging)
            return;

        string? znaki = GetZnaki(box);
        int max = GetMax(box);

        string Oczysc(string s)
        {
            if (znaki is { Length: > 0 })
                s = Regex.Replace(s, $"[^{znaki}]", "");

            return max > 0 && s.Length > max ? s[..max] : s;
        }

        string text = box.Text;
        string czysty = Oczysc(text);

        if (czysty == text)
            return;

        // Kursor zostaje za ostatnim wpisanym znakiem: cofamy go o to, co wypadło przed nim.
        int kursor = Math.Min(box.SelectionStart, text.Length);

        box.Text = czysty;
        box.SelectionStart = Oczysc(text[..kursor]).Length;
    }
}
