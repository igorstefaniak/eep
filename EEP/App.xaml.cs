using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace EEP;

public partial class App : Application
{
    private Window? _window;

    public App() => InitializeComponent();

    /// <summary>Okno programu - okna wyboru pliku na Windows muszą znać jego uchwyt.</summary>
    internal static Window MainWindow { get; private set; } = null!;

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        MainView view = new();

        _window = new Window { Content = view, Title = "Elektroniczna Ewidencja Przychodów" };
        MainWindow = _window;

#if WINDOWS
        // Mica tylko w WinAppSDK - na Skii tło daje MainView (not_win:Background).
        _window.SystemBackdrop = new MicaBackdrop();
#endif

        // Pasek zadań i Alt+Tab; AppWindow chce pliku .ico.
        _window.AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "logo.ico"));

        view.TitleBar.Attach(_window);

        _window.Activate();
    }
}
