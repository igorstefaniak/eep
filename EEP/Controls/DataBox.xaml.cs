using System.Globalization;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using Windows.UI.Core;

namespace EEP.Controls;

/// <summary>Pole daty: wpisywanie (RRRR-MM-DD lub DD.MM.RRRR) albo wybór z kalendarza.</summary>
public sealed partial class DataBox : UserControl
{
    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(nameof(Text), typeof(string), typeof(DataBox), new PropertyMetadata(""));

    public static readonly DependencyProperty HeaderProperty =
        DependencyProperty.Register(nameof(Header), typeof(object), typeof(DataBox), new PropertyMetadata(null));

    // Zaznaczenie daty przy otwieraniu kalendarza też wywołuje SelectedDatesChanged - to nie jest wybór użytkownika.
    private bool _syncing;

    public DataBox()
    {
        InitializeComponent();

        // W komórce tabeli nie ma nagłówka - czytnik ekranu bierze nazwę pola z AutomationProperties.Name kontrolki.
        Loaded += (_, _) =>
        {
            if (Header is null)
                AutomationProperties.SetName(Box, AutomationProperties.GetName(this));
        };

        // Przycisk czyszczenia (X) pola tekstowego wchodzi na przycisk kalendarza, a TextBox nie ma właściwości,
        // żeby go wyłączyć. Powstaje dopiero przy fokusie, a stany wizualne przełączają mu tylko Visibility -
        // więc przy fokusie dostaje zerową szerokość i przezroczystość, które zostają.
        Box.GotFocus += (_, _) =>
        {
            if (FindPart(Box, "DeleteButton") is FrameworkElement deleteButton)
            {
                deleteButton.Width = 0;
                deleteButton.Opacity = 0;
                deleteButton.IsHitTestVisible = false;
            }
        };
    }

    internal static FrameworkElement? FindPart(DependencyObject parent, string name)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, i);

            if (child is FrameworkElement element && element.Name == name)
                return element;

            if (FindPart(child, name) is { } found)
                return found;
        }

        return null;
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public object? Header
    {
        get => GetValue(HeaderProperty);
        set => SetValue(HeaderProperty, value);
    }

    // Po wpisaniu "4.12.2026" pole pokazuje to, co pójdzie do XML: 2026-12-04. Błędne zostaje - zapis je zgłosi.
    private void Normalize()
    {
        if (JpkEwp.ParseDate(Text) is DateOnly d)
            Text = Iso(d);
    }

    private static string Iso(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private void Box_LostFocus(object sender, RoutedEventArgs e) => Normalize();

    private void Box_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        bool alt = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Menu).HasFlag(CoreVirtualKeyStates.Down);

        if (e.Key == VirtualKey.F4 || (alt && e.Key == VirtualKey.Down))
        {
            FlyoutBase.ShowAttachedFlyout(Box);
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.Enter)
        {
            // Bez Handled: Enter idzie dalej i TableView zatwierdza komórkę już z poprawioną datą.
            Normalize();
        }
    }

    private void CalendarButton_Click(object sender, RoutedEventArgs e) => FlyoutBase.ShowAttachedFlyout(Box);

    private void CalendarFlyout_Opening(object? sender, object e)
    {
        _syncing = true;
        Calendar.SelectedDates.Clear();

        if (JpkEwp.ParseDate(Text) is DateOnly d)
        {
            DateTimeOffset date = new(d.ToDateTime(TimeOnly.MinValue));
            Calendar.SelectedDates.Add(date);
            Calendar.SetDisplayDate(date);
        }
        else
        {
            Calendar.SetDisplayDate(DateTimeOffset.Now);
        }

        _syncing = false;
    }

    private void Calendar_SelectedDatesChanged(CalendarView sender, CalendarViewSelectedDatesChangedEventArgs e)
    {
        if (_syncing || e.AddedDates.Count == 0)
            return;

        Text = Iso(DateOnly.FromDateTime(e.AddedDates[0].DateTime));
        FlyoutBase.GetAttachedFlyout(Box).Hide();
        Box.Focus(FocusState.Programmatic);
    }
}
