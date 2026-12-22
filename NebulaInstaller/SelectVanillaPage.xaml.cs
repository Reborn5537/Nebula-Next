using System.Windows;
using System.Windows.Controls;

namespace NebulaInstaller;

public partial class SelectVanillaPage : Page
{
    public SelectVanillaPage()
    {
        InitializeComponent();

        var found = AUInstalling.FindAmongUs().ToArray();
        var candidates = found.Where(c => AUInstalling.IsVanillaAmongUsDirectory(c.path)).ToArray();
        var modded = found.Where(c => !AUInstalling.IsVanillaAmongUsDirectory(c.path)).Select(c => c.platform == GamePlatform.Steam ? "Steam" : "Epic Games").ToArray();
        if (modded.Length > 0)
        {
            ModdedNoteText.Text = $"※ {string.Join("と", modded)}のゲームディレクトリで、他のModが導入されたAmong Usが見つかりました。";
            ModdedNoteText.Visibility = Visibility.Visible;
        }
        if (candidates.Length > 0)
        {
            GuideText.Text = "Nebula on the Ship導入のコピー元とするAmong Usを選択してください。";
            foreach (var (path, platform) in candidates)
            {
                var button = new Button
                {
                    Content = $"[{platform}]  {path}",
                    HorizontalAlignment = HorizontalAlignment.Left,
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Height = 30,
                    Padding = new Thickness(10, 0, 10, 0),
                    Margin = new Thickness(0, 0, 0, 6),
                };
                button.Click += (_, _) => MainWindow.Instance.OpenPage(new SelectInstallToPage(path, platform));
                CandidatesPanel.Children.Add(button);
            }
            DetectedPanel.Visibility = Visibility.Visible;
            SelectButton.Visibility = Visibility.Collapsed;
        }
    }

    private void ClickNext(object sender, RoutedEventArgs e)
    {
        string? path = AUInstalling.GetAmongUsDirectoryPath();

        if (path == null)
        {
            if (DetectedPanel.Visibility != Visibility.Visible) Application.Current.Shutdown();
            return;
        }

        if (!AUInstalling.IsVanillaAmongUsDirectory(path!))
            MainWindow.Instance.OpenPage(new SelectVanillaPageAgain());
        else
            MainWindow.Instance.OpenPage(new SelectPlatformPage(path!));
    }

    private void ClickPrev(object sender, RoutedEventArgs e)
    {
        MainWindow.Instance.OpenPage(new StartPage());
    }
}
