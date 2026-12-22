using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace NebulaInstaller;

public partial class InstallingPage : Page
{
    public InstallingPage(string vanillaDirectoryPath, string installToDirectoryPath, GamePlatform platform, bool setSteamLaunch, bool steamWasShutDown)
    {
        InitializeComponent();

        _ = Install(vanillaDirectoryPath, installToDirectoryPath, platform, setSteamLaunch, steamWasShutDown);
    }

    private async Task Install(string vanillaDirectoryPath, string installToDirectoryPath, GamePlatform platform, bool setSteamLaunch, bool steamWasShutDown)
    {
        var progress = new Progress<AUInstalling.InstallProgress>(p =>
        {
            PhaseText.Text = p.Phase;
            FileText.Text = p.FileName;
            double rate = p.TotalBytes > 0 ? (double)p.DoneBytes / p.TotalBytes : 0;
            Bar.Value = rate;
            PercentText.Text = $"{rate * 100:0}%  ({p.DoneBytes / 1024 / 1024} / {p.TotalBytes / 1024 / 1024} MB)";
        });

        try
        {
            await AUInstalling.CoInstall(vanillaDirectoryPath, installToDirectoryPath, platform, progress);
        }
        catch
        {
            MainWindow.Instance.OpenPage(new FailedPage());
            return;
        }

        string? note = null;
        ulong? steamGameId = setSteamLaunch ? AddSteamShortcut(installToDirectoryPath, out note) : null;

        var finish = new FinishPage(installToDirectoryPath, steamGameId, note);
        MainWindow.Instance.OpenPage(steamWasShutDown ? new SteamRestartPage(() => finish) : finish);
    }

    static private ulong? AddSteamShortcut(string installToDirectoryPath, out string? note)
    {
        note = null;
        var config = SteamHelper.GetMostRecentUserConfigDirectory();
        if (config == null)
        {
            note = "Steamの設定が見つからなかったため、Steamのライブラリには追加していません。";
            return null;
        }
        var gameId = SteamShortcuts.AddNoSShortcut(config, installToDirectoryPath);
        if (gameId == null) note = "Steamのライブラリに追加できませんでした。";
        return gameId;
    }
}
