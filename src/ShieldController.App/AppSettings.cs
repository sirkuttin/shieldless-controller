using System.Text.Json;
using System.Text.Json.Serialization;
using ShieldController.Core.Bridge;

namespace ShieldController.App;

/// <summary>User settings, stored as JSON in %LOCALAPPDATA%\ShieldController\settings.json.</summary>
internal sealed class AppSettings
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public NvidiaButtonAction NvidiaButton { get; set; } = NvidiaButtonAction.GameBar;

    /// <summary>Volume (percent) the controller's headphone output starts at when it becomes active; null = leave alone.</summary>
    public int? HeadphoneStartVolume { get; set; } = 10;

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ShieldController", "settings.json");

    /// <summary>Loads the settings, falling back to defaults if the file is missing or unreadable.</summary>
    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), JsonOptions) ?? new AppSettings();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
        }
        return new AppSettings();
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, JsonOptions));
    }
}
