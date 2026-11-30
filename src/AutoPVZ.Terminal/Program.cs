using System.Windows;

namespace AutoPVZ.Terminal;

public static class Program
{
    [STAThread]
    public static void Main()
    {
        var application = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        application.Run(new TerminalWindow());
    }
}
