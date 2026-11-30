using System.Windows;

namespace Vaganymester;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        UiLanguage.Load();

        var selector = new GameModeDialog(isHardcore: false, isStartup: true);
        if (selector.ShowDialog() != true || selector.SelectedMap is not { } map)
        {
            Shutdown();
            return;
        }

        UiLanguage.Save();
        MainWindow = new MainWindow(selector.IsHardcore, map);
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        MainWindow.Show();
    }
}
