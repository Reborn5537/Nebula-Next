using System.Windows;
using System.Windows.Controls;

namespace NebulaInstaller;

public partial class RevertSteamFinishPage : Page
{
    public RevertSteamFinishPage(bool succeeded)
    {
        InitializeComponent();
        MessageText.Text = succeeded
            ? "Steamのライブラリから「Among Us NoS」を削除しました。"
            : "Steamのライブラリから「Among Us NoS」を削除できませんでした。\n\nSteamのライブラリで「Among Us NoS」を右クリックし、[管理]→[非Steamゲームをライブラリから削除]で削除してください。";
    }

    private void ClickExit(object sender, RoutedEventArgs e)
    {
        Application.Current.Shutdown();
    }
}
