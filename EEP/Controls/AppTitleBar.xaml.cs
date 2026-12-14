using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace EEP.Controls;

/// <summary>
/// Pasek tytułu rysowany przez program: obszar przeciągania z tytułem i własne przyciski okna.
/// </summary>
public sealed partial class AppTitleBar : UserControl
{
    public AppTitleBar() => InitializeComponent();

    public string Title
    {
        get => TitleText.Text;
        set => TitleText.Text = value;
    }

    /// <summary>Zastępuje systemowy pasek okna tym paskiem.</summary>
    public void Attach(Window window)
    {
        window.ExtendsContentIntoTitleBar = true;
        window.SetTitleBar(DragArea);

        CloseBtn.Click += (_, _) => window.Close();

        // Minimalizacja i maksymalizacja działają tylko przez OverlappedPresenter.
        if (window.AppWindow.Presenter is not OverlappedPresenter presenter)
            return;

        // Bez systemowego paska znikają też systemowe przyciski - zostają nasze.
        presenter.SetBorderAndTitleBar(true, false);

        MinimizeBtn.Click += (_, _) => presenter.Minimize();

        MaximizeBtn.Click += (_, _) =>
        {
            if (presenter.State == OverlappedPresenterState.Maximized)
                presenter.Restore();
            else
                presenter.Maximize();
        };
    }
}
