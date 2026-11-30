using System.Windows;

namespace AutoPVZ.Admin;

public static class Program
{
    [STAThread]
    public static void Main()
    {
        var application = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        application.Run(new AdminWindow());
    }
}
