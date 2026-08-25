namespace GitProfileManager.Services;

public sealed class AppPaths
{
    public string AppDirectory { get; } = ResolveAppDirectory();
    public string ConfigDirectory => Path.Combine(AppDirectory, "config");
    public string GitConfigDirectory => Path.Combine(ConfigDirectory, "git");
    public string BackupsDirectory => Path.Combine(ConfigDirectory, "backups");
    public string ProfilesFile => Path.Combine(ConfigDirectory, "profiles.json");
    public string UserGitConfigFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".gitconfig");

    public void EnsureDirectories()
    {
        Directory.CreateDirectory(ConfigDirectory);
        Directory.CreateDirectory(GitConfigDirectory);
        Directory.CreateDirectory(BackupsDirectory);
    }

    public string GetProfileGitConfigPath(string profileId, string profileName)
    {
        var safeName = FileNameSanitizer.ToSafeFileName(string.IsNullOrWhiteSpace(profileName) ? profileId : profileName);
        return Path.Combine(GitConfigDirectory, $"{safeName}-{profileId[..Math.Min(8, profileId.Length)]}.gitconfig");
    }

    private static string ResolveAppDirectory()
    {
        var location = Environment.ProcessPath;
        if (!string.IsNullOrWhiteSpace(location))
        {
            return Path.GetDirectoryName(location)!;
        }

        return AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }
}
