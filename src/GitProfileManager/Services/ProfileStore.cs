using System.Text.Json;
using GitProfileManager.Models;

namespace GitProfileManager.Services;

public sealed class ProfileStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public AppSettings Load(AppPaths paths)
    {
        paths.EnsureDirectories();
        if (!File.Exists(paths.ProfilesFile))
        {
            return new AppSettings();
        }

        var json = File.ReadAllText(paths.ProfilesFile);
        var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
        settings.Profiles ??= [];
        foreach (var profile in settings.Profiles)
        {
            if (string.IsNullOrWhiteSpace(profile.Id))
            {
                profile.Id = Guid.NewGuid().ToString("N");
            }

            if (string.IsNullOrWhiteSpace(profile.SshHost))
            {
                profile.SshHost = "github.com";
            }
        }

        return settings;
    }

    public void Save(AppPaths paths, AppSettings settings)
    {
        paths.EnsureDirectories();
        var json = JsonSerializer.Serialize(settings, JsonOptions);
        File.WriteAllText(paths.ProfilesFile, json);
    }
}
