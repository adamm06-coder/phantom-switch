using System.IO;
using System.Windows;
using PhantomSwitch.Core;

namespace PhantomSwitch.App;
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var store = new SessionStore(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PhantomSwitch", "Sessions"));
        MainWindow = new MainWindow(store); MainWindow.Show();
    }
}
