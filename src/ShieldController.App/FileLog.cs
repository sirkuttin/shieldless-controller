namespace ShieldController.App;

/// <summary>Appends timestamped lines to %LOCALAPPDATA%\ShieldController\log.txt, starting fresh when it grows past 1 MB.</summary>
internal sealed class FileLog
{
    private const long MaxBytes = 1024 * 1024;
    private readonly object _lock = new();

    public FileLog()
    {
        Directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ShieldController");
        System.IO.Directory.CreateDirectory(Directory);
        FilePath = Path.Combine(Directory, "log.txt");
    }

    public string Directory { get; }
    public string FilePath { get; }

    public void Write(string message)
    {
        lock (_lock)
        {
            try
            {
                if (File.Exists(FilePath) && new FileInfo(FilePath).Length > MaxBytes)
                    File.Move(FilePath, FilePath + ".old", overwrite: true);
                File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}{Environment.NewLine}");
            }
            catch (IOException)
            {
                // Logging must never take the app down.
            }
        }
    }
}
