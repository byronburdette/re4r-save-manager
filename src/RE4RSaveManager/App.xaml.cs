using System.Windows;
using System.Windows.Media;

namespace RE4RSaveManager;

public partial class App : Application
{
    internal static App CreateApplication()
    {
        var app = new App();
        app.InitializeComponent();
        Wpf.Ui.Appearance.ApplicationAccentColorManager.Apply(Color.FromRgb(220, 190, 137),
         Color.FromRgb(236, 209, 163), Color.FromRgb(220, 190, 137), Color.FromRgb(196, 158, 98));
        return app;
    }
}
