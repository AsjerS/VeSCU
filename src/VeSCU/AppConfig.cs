using System.Text.Json.Serialization;
using Tomlyn.Model;
using VeCore;
using VeSCU.ConfigDialogs;

namespace VeSCU;

internal sealed partial class AppConfig
    : AppConfigHandler<AppConfig, AppInfo>, IConfigMigrations
{
    public static Action<TomlTable>[] Migrations { get; } =
    [
        ToV2,
    ];

    public sealed record SavingSection(
        string Directory = "%USERPROFILE%\\Pictures\\Screenshots",
        string Filename = "Screenshot_{yyyy}-{MM}-{dd}_{HH}-{mm}-{ss}",
        bool CopyToClipboard = false
    );

    public enum InputFormat
    {
        Ppm,
        Png
    }

    public sealed record EncoderSection(
        string Path = "cwebp.exe",
        string Arguments = "-q 90 -m 6 -o {Output} -- -",
        [property: JsonConverter(typeof(JsonStringEnumConverter))]
        InputFormat InputFormat = InputFormat.Png,
        string Extension = ".webp"
    );

    public AppHotkey Hotkey { get; set; } = new();
    public SavingSection Saving { get; set; } = new();
    public EncoderSection Encoder { get; set; } = new();

    public static AppConfig? Load()
    {
        var config = Load(AppPaths.ConfigFile);
        if (config is not null) return config;

        if (ConfigDialog.Prompt<EncoderDialog, EncoderSection>(out var encoder))
        {
            return new AppConfig { Encoder = encoder }.Save();
        }

        return null;
    }

    public AppConfig Save() => Save(AppPaths.ConfigFile);

    private static void ToV2(TomlTable model)
    {
        if (model.TryGetValue("Saving", out var savingObj)
            && savingObj is TomlTable saving
            && saving.TryGetValue("Extension", out var ext))
        {
            saving.Remove("Extension");

            if (model.TryGetValue("Encoder", out var encoderObj)
                && encoderObj is TomlTable encoder)
            {
                encoder["Extension"] = ext;
            }
            else
            {
                model["Encoder"] = new TomlTable { ["Extension"] = ext };
            }
        }
    }
}
