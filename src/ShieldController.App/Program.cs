namespace ShieldController.App;

static class Program
{
    private const string MutexName = @"Local\ShieldController.App";

    /// <summary>Signalled by "ShieldController.exe --exit" to ask the running instance to quit cleanly.</summary>
    public const string ExitEventName = @"Local\ShieldController.Exit";

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Contains("--exit", StringComparer.OrdinalIgnoreCase))
            return RequestExit();

        using var singleInstance = new Mutex(true, MutexName, out bool isFirst);
        if (!isFirst)
        {
            MessageBox.Show("Shieldless Controller is already running. Look for its icon in the system tray.",
                "Shieldless Controller", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return 0;
        }

        ApplicationConfiguration.Initialize();
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        using var app = new TrayApplication();
        Application.Run(app);
        return 0;
    }

    // Used by the uninstaller: a clean exit unhides the controllers in HidHide, a forced kill would leave them hidden.
    private static int RequestExit()
    {
        if (!EventWaitHandle.TryOpenExisting(ExitEventName, out var exitEvent))
            return 0;
        using (exitEvent)
            exitEvent.Set();
        // Wait until the instance has released its mutex (or give up after 10 seconds).
        for (int i = 0; i < 100; i++)
        {
            if (!Mutex.TryOpenExisting(MutexName, out var mutex))
                return 0;
            mutex.Dispose();
            Thread.Sleep(100);
        }
        return 1;
    }
}
