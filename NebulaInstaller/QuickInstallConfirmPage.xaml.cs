using System.Windows;
using System.Windows.Controls;

namespace NebulaInstaller;

public partial class QuickInstallConfirmPage : Page
{
    private readonly string vanillaDirectoryPath;
    private readonly string installToDirectoryPath;
    private readonly bool setSteamLaunch;
    private readonly Page prev;

    public QuickInstallConfirmPage(string vanillaDirectoryPath, string installToDirectoryPath, Page prev)
    {
        InitializeComponent();
        this.vanillaDirectoryPath = vanillaDirectoryPath;
        this.installToDirectoryPath = installToDirectoryPath;
        this.prev = prev;

        VanillaPathText.Text = vanillaDirectoryPath;
        InstallToPathText.Text = installToDirectoryPath;

        setSteamLaunch = SteamHelper.GetMostRecentLocalConfigPath() != null;
        if (!setSteamLaunch)
        {
            SteamLabel.Visibility = Visibility.Collapsed;
            SteamText.Visibility = Visibility.Collapsed;
        }
    }

    private void ClickInstall(object sender, RoutedEventArgs e)
    {
        if (setSteamLaunch && SteamHelper.IsSteamRunning())
            MainWindow.Instance.OpenPage(new SteamShutdownPage(
                () => new InstallingPage(vanillaDirectoryPath, installToDirectoryPath, GamePlatform.Steam, true, true),
                () => this));
        else
            MainWindow.Instance.OpenPage(new InstallingPage(vanillaDirectoryPath, installToDirectoryPath, GamePlatform.Steam, setSteamLaunch, false));
    }

    private void ClickPrev(object sender, RoutedEventArgs e)
    {
        MainWindow.Instance.OpenPage(prev);
    }
}
