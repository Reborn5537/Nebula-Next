using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace NebulaInstaller;

public partial class StartPage : Page
{
    public StartPage()
    {
        InitializeComponent();
        if (SteamHelper.AnyAccountLaunchesNoS()) RevertSteamButton.Visibility = Visibility.Visible;
    }

    private void ClickNext(object sender, RoutedEventArgs e)
    {
        MainWindow.Instance.OpenPage(SelectInstallModePage.Create());
    }

    private void ClickExit(object sender, RoutedEventArgs e)
    {
        Application.Current.Shutdown();
    }

    private void ClickRevertSteam(object sender, RoutedEventArgs e)
    {
        if (SteamHelper.IsSteamRunning())
            MainWindow.Instance.OpenPage(new SteamShutdownPage(() => RevertSteam(true), () => new StartPage()));
        else
            MainWindow.Instance.OpenPage(RevertSteam(false));
    }

    static private Page RevertSteam(bool steamWasShutDown)
    {
        var finish = new RevertSteamFinishPage(SteamHelper.RevertAll());
        return steamWasShutDown ? new SteamRestartPage(() => finish) : finish;
    }
}
