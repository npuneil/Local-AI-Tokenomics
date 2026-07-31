using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;

namespace SurfaceTokenomics_App;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        RootGrid.RequestedTheme = ElementTheme.Light;
        Title = "Surface Tokenomics — the financial case for local AI on Surface";
        AppWindow.SetIcon("Assets/AppIcon.ico");
        if (AppWindow.Presenter is OverlappedPresenter p)
        {
            p.PreferredMinimumWidth = 1100;
            p.PreferredMinimumHeight = 760;
        }
        AppWindow.Resize(new Windows.Graphics.SizeInt32(1440, 940));
    }
}
