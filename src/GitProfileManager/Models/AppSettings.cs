namespace GitProfileManager.Models;

public sealed class AppSettings
{
    public string Language { get; set; } = "vi";
    public List<GitProfile> Profiles { get; set; } = [];
}
