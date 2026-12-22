using System.Windows;
using System.Windows.Controls;

namespace NebulaInstaller;

public partial class SteamShutdownPage : Page
{
    private readonly Func<Page> next;
    private readonly Func<Page> prev;
    private bool proceeded = false;
    private readonly System.Windows.Threading.DispatcherTimer timer;

    public SteamShutdownPage(Func<Page> next, Func<Page> prev)
    {
        InitializeComponent();
        this.next = next;
        this.prev = prev;

        //ユーザーが自分でSteamを終了した場合も先に進む。
        timer = new() { Interval = TimeSpan.FromMilliseconds(500) };
        timer.Tick += (_, _) => { if (!SteamHelper.IsSteamRunning()) Proceed(); };
        timer.Start();
    }

    private void Proceed()
    {
        if (proceeded) return;
        proceeded = true;
        timer.Stop();
        MainWindow.Instance.OpenPage(next.Invoke());
    }

    private async void ClickShutdown(object sender, RoutedEventArgs e)
    {
        ShutdownButton.IsEnabled = false;
        BackButton.IsEnabled = false;
        MessageText.Text = "Steamを終了しています。しばらくお待ちください...";
        if (await SteamHelper.ShutdownSteam(TimeSpan.FromSeconds(60)))
        {
            Proceed();
        }
        else if (!proceeded)
        {
            MessageText.Text = "Steamを終了できませんでした。\nSteamをご自身で終了してください。終了すると先に進みます。";
            BackButton.IsEnabled = true;
        }
    }

    private void ClickPrev(object sender, RoutedEventArgs e)
    {
        proceeded = true;
        timer.Stop();
        MainWindow.Instance.OpenPage(prev.Invoke());
    }
}
