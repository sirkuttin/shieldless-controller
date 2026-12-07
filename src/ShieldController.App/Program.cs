namespace ShieldController.App;

static class Program
{
    [STAThread]
    static void Main()
    {
        using var singleInstance = new Mutex(true, @"Local\ShieldController.App", out bool isFirst);
        if (!isFirst)
        {
            MessageBox.Show("SHIELD Controller is already running. Look for its icon in the system tray.",
                "SHIELD Controller", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        ApplicationConfiguration.Initialize();
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        using var app = new TrayApplication();
        Application.Run(app);
    }
}
