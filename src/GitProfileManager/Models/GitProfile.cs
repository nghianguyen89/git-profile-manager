namespace GitProfileManager.Models;

public sealed class GitProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string ProfileName { get; set; } = "";
    public string RootFolder { get; set; } = "";
    public string UserName { get; set; } = "";
    public string UserEmail { get; set; } = "";
    public AuthenticationMode Authentication { get; set; } = AuthenticationMode.Ssh;
    public string SshPrivateKeyPath { get; set; } = "";
    public string SshHost { get; set; } = "github.com";
    public int? SshPort { get; set; }
    public DateTimeOffset? LastAppliedAt { get; set; }
}
