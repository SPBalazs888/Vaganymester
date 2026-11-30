using System.Windows;

namespace Vaganymester;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        UiLanguage.Load();

        var selector = new GameModeDialog(isHardcore: false, chooseLanguage: true);
        if (selector.ShowDialog() != true)
        {
            Shutdown();
            return;
        }

        UiLanguage.Save();
        MainWindow = new MainWindow(selector.IsHardcore);
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        MainWindow.Show();
    }
}
