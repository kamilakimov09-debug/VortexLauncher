namespace VortexLauncher;
public partial class App : System.Windows.Application
{
    public App() => DispatcherUnhandledException += (_, e) =>
    {
        System.Windows.MessageBox.Show(e.Exception.Message, "VORTEX LAUNCHER");
        e.Handled = true;
    };
}
