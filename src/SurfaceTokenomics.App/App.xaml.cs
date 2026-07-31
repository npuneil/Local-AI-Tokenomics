using Microsoft.UI.Xaml;

namespace SurfaceTokenomics_App;

public partial class App : Application
{
    private Window? _window;

    // Exposed so child controls can obtain the window handle (e.g. for file pickers).
    public static Window? Window { get; private set; }

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = new MainWindow();
        Window = _window;
        _window.Activate();
    }
}
