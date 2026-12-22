using System.Windows;
using System.Windows.Controls;

namespace NebulaInstaller;

public partial class SteamRestartPage : Page
{
    private readonly Func<Page> next;

    public SteamRestartPage(Func<Page> next)
    {
        InitializeComponent();
        this.next = next;
    }

    private void ClickStart(object sender, RoutedEventArgs e)
    {
        SteamHelper.StartSteam();
        MainWindow.Instance.OpenPage(next.Invoke());
    }

    private void ClickSkip(object sender, RoutedEventArgs e)
    {
        MainWindow.Instance.OpenPage(next.Invoke());
    }
}
