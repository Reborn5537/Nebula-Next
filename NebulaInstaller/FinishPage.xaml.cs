using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace NebulaInstaller;

public partial class FinishPage : Page
{
    string installToDirectoryPath;
    ulong? steamGameId;
    public FinishPage(string installToDirectoryPath, ulong? steamGameId, string? note)
    {
        InitializeComponent();

        this.installToDirectoryPath = installToDirectoryPath;
        this.steamGameId = steamGameId;

        if (steamGameId != null) note = "Steamのライブラリに「Among Us NoS」を追加しました。Steamから Nebula on the Ship を起動できます。";
        if (note != null)
        {
            NoteText.Text = note;
            NoteText.Visibility = Visibility.Visible;
        }
    }

    private void ClickBoot(object sender, RoutedEventArgs e)
    {
        if (steamGameId != null)
            SteamHelper.LaunchViaSteam(steamGameId.Value);
        else
            Process.Start(installToDirectoryPath + Path.DirectorySeparatorChar + "Among Us.exe");
        Application.Current.Shutdown();
    }

    private void ClickExit(object sender, RoutedEventArgs e)
    {
        Application.Current.Shutdown();
    }
}
