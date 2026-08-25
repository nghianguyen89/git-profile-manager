using System.Text;
using System.Text.RegularExpressions;
using GitProfileManager.Models;

namespace GitProfileManager.Services;

public sealed class GitProfileService
{
    private const string MarkerPrefix = "# Git Profile Manager:";
    private const string MarkerEndPrefix = "# /Git Profile Manager:";

    public ApplyResult ApplyProfile(AppPaths paths, GitProfile profile)
    {
        ValidateProfile(profile);
        paths.EnsureDirectories();

        var profileConfigPath = paths.GetProfileGitConfigPath(profile.Id, profile.ProfileName);
        WriteProfileGitConfig(profile, profileConfigPath);

        var backupPath = BackupUserGitConfig(paths);
        UpsertIncludeRule(paths.UserGitConfigFile, profile, profileConfigPath);
        profile.LastAppliedAt = DateTimeOffset.Now;

        return new ApplyResult(profileConfigPath, backupPath);
    }

    public void RemoveProfile(AppPaths paths, GitProfile profile)
    {
        paths.EnsureDirectories();
        BackupUserGitConfig(paths);
        RemoveManagedBlocks(paths.UserGitConfigFile, profile.Id, null, null);
    }

    public async Task<VerificationResult> VerifyProfileAsync(AppPaths paths, GitProfile profile, ProcessRunner runner, CancellationToken cancellationToken = default)
    {
        var repo = await Task.Run(() => FindGitRepository(profile.RootFolder, cancellationToken), cancellationToken);
        if (!string.IsNullOrWhiteSpace(repo))
        {
            var result = await runner.RunAsync("git", $"-C \"{repo}\" config --show-origin --get user.email", null, TimeSpan.FromSeconds(10), cancellationToken);
            var ok = result.ExitCode == 0 && result.CombinedOutput.Contains(profile.UserEmail, StringComparison.OrdinalIgnoreCase);
            return new VerificationResult(ok, repo, result.CombinedOutput.Trim());
        }

        var profileConfigPath = paths.GetProfileGitConfigPath(profile.Id, profile.ProfileName);
        var userConfig = File.Exists(paths.UserGitConfigFile) ? File.ReadAllText(paths.UserGitConfigFile) : "";
        var expectedRoot = NormalizeGitPath(EnsureTrailingSlash(profile.RootFolder));
        var expectedPath = NormalizeGitPath(profileConfigPath);
        var includeExists = userConfig.Contains($"gitdir/i:{expectedRoot}", StringComparison.OrdinalIgnoreCase)
                            && userConfig.Contains(expectedPath, StringComparison.OrdinalIgnoreCase);
        var generatedExists = File.Exists(profileConfigPath) && File.ReadAllText(profileConfigPath).Contains(profile.UserEmail, StringComparison.OrdinalIgnoreCase);
        var message = includeExists && generatedExists
            ? "No repo found under root. Generated config and include rule look OK."
            : "No repo found quickly under root. Apply the profile, then verify again from a repo folder or after a repo exists.";
        return new VerificationResult(includeExists && generatedExists, null, message);
    }

    public async Task<VerificationResult> TestSshAsync(GitProfile profile, ProcessRunner runner, CancellationToken cancellationToken = default)
    {
        if (profile.Authentication != AuthenticationMode.Ssh)
        {
            return new VerificationResult(false, null, "Authentication is not SSH for this profile.");
        }

        var host = string.IsNullOrWhiteSpace(profile.SshHost) ? "github.com" : profile.SshHost.Trim();
        var keyPart = string.IsNullOrWhiteSpace(profile.SshPrivateKeyPath) ? "" : $"-i \"{profile.SshPrivateKeyPath}\" -o IdentitiesOnly=yes ";
        var portPart = profile.SshPort is > 0 ? $"-p {profile.SshPort.Value} " : "";
        var options = "-o BatchMode=yes -o StrictHostKeyChecking=accept-new -o ConnectTimeout=10 ";
        var args = $"-T {keyPart}{portPart}{options}git@{host}";
        var result = await runner.RunAsync("ssh", args, null, TimeSpan.FromSeconds(15), cancellationToken);
        var output = result.CombinedOutput.Trim();
        var githubSuccess = output.Contains("successfully authenticated", StringComparison.OrdinalIgnoreCase);
        var ok = result.ExitCode == 0 || githubSuccess;
        return new VerificationResult(ok, null, $"Exit code: {result.ExitCode}{Environment.NewLine}{output}");
    }

    public string GetStatus(AppPaths paths)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"Portable config: {paths.ConfigDirectory}");
        builder.AppendLine($"User .gitconfig: {paths.UserGitConfigFile}");
        builder.AppendLine(File.Exists(paths.UserGitConfigFile) ? "User .gitconfig exists." : "User .gitconfig does not exist yet.");
        builder.AppendLine();

        if (File.Exists(paths.UserGitConfigFile))
        {
            var managedCount = Regex.Matches(File.ReadAllText(paths.UserGitConfigFile), Regex.Escape(MarkerPrefix), RegexOptions.IgnoreCase).Count;
            builder.AppendLine($"Managed include rules: {managedCount}");
        }

        return builder.ToString();
    }

    private static void ValidateProfile(GitProfile profile)
    {
        if (string.IsNullOrWhiteSpace(profile.ProfileName)) throw new InvalidOperationException("Profile name is required.");
        if (string.IsNullOrWhiteSpace(profile.RootFolder)) throw new InvalidOperationException("Root folder is required.");
        if (string.IsNullOrWhiteSpace(profile.UserName)) throw new InvalidOperationException("Git user.name is required.");
        if (string.IsNullOrWhiteSpace(profile.UserEmail)) throw new InvalidOperationException("Git user.email is required.");
        if (!Directory.Exists(profile.RootFolder)) throw new InvalidOperationException("Root folder does not exist.");
        if (profile.Authentication == AuthenticationMode.Ssh && !string.IsNullOrWhiteSpace(profile.SshPrivateKeyPath) && !File.Exists(profile.SshPrivateKeyPath))
        {
            throw new InvalidOperationException("SSH private key path does not exist.");
        }
    }

    private static void WriteProfileGitConfig(GitProfile profile, string profileConfigPath)
    {
        var lines = new List<string>
        {
            "# Generated by Git Profile Manager. Edit in the app when possible.",
            "[user]",
            $"    name = {EscapeGitConfigValue(profile.UserName)}",
            $"    email = {EscapeGitConfigValue(profile.UserEmail)}"
        };

        if (profile.Authentication == AuthenticationMode.Ssh && !string.IsNullOrWhiteSpace(profile.SshPrivateKeyPath))
        {
            var command = $"ssh -i \"{profile.SshPrivateKeyPath}\" -o IdentitiesOnly=yes";
            if (profile.SshPort is > 0)
            {
                command += $" -p {profile.SshPort.Value}";
            }

            lines.Add("[core]");
            lines.Add($"    sshCommand = {command}");
        }

        File.WriteAllText(profileConfigPath, string.Join(Environment.NewLine, lines) + Environment.NewLine, new UTF8Encoding(false));
    }

    private static string BackupUserGitConfig(AppPaths paths)
    {
        paths.EnsureDirectories();
        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
        var backupPath = Path.Combine(paths.BackupsDirectory, $".gitconfig.{stamp}.bak");
        var suffix = 1;
        while (File.Exists(backupPath))
        {
            backupPath = Path.Combine(paths.BackupsDirectory, $".gitconfig.{stamp}-{suffix}.bak");
            suffix++;
        }

        if (File.Exists(paths.UserGitConfigFile))
        {
            File.Copy(paths.UserGitConfigFile, backupPath, overwrite: false);
        }
        else
        {
            File.WriteAllText(backupPath, "# .gitconfig did not exist before Git Profile Manager wrote it." + Environment.NewLine);
        }

        return backupPath;
    }

    private static void UpsertIncludeRule(string userGitConfigPath, GitProfile profile, string profileConfigPath)
    {
        var root = NormalizeGitPath(EnsureTrailingSlash(profile.RootFolder));
        var includePath = NormalizeGitPath(profileConfigPath);
        var content = File.Exists(userGitConfigPath) ? File.ReadAllText(userGitConfigPath) : "";
        content = RemoveManagedBlocksFromContent(content, profile.Id, root, includePath).TrimEnd();

        var block = string.Join(Environment.NewLine, new[]
        {
            $"{MarkerPrefix} {profile.Id} ({profile.ProfileName})",
            $"[includeIf \"gitdir/i:{root}\"]",
            $"    path = {includePath}",
            $"{MarkerEndPrefix} {profile.Id}"
        });

        var updated = string.IsNullOrWhiteSpace(content)
            ? block + Environment.NewLine
            : content + Environment.NewLine + Environment.NewLine + block + Environment.NewLine;
        File.WriteAllText(userGitConfigPath, updated, new UTF8Encoding(false));
    }

    private static void RemoveManagedBlocks(string userGitConfigPath, string profileId, string? root, string? includePath)
    {
        var content = File.Exists(userGitConfigPath) ? File.ReadAllText(userGitConfigPath) : "";
        File.WriteAllText(userGitConfigPath, RemoveManagedBlocksFromContent(content, profileId, root, includePath).TrimEnd() + Environment.NewLine, new UTF8Encoding(false));
    }

    private static string RemoveManagedBlocksFromContent(string content, string profileId, string? root, string? includePath)
    {
        if (string.IsNullOrWhiteSpace(content)) return "";

        var lines = content.Replace("\r\n", "\n").Split('\n').ToList();
        var output = new List<string>();
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            if (line.StartsWith(MarkerPrefix, StringComparison.OrdinalIgnoreCase))
            {
                var block = new List<string> { line };
                while (i + 1 < lines.Count)
                {
                    i++;
                    block.Add(lines[i]);
                    if (lines[i].StartsWith(MarkerEndPrefix, StringComparison.OrdinalIgnoreCase)) break;
                }

                var blockText = string.Join("\n", block);
                var matchesId = blockText.Contains(profileId, StringComparison.OrdinalIgnoreCase);
                var matchesRoot = !string.IsNullOrWhiteSpace(root) && blockText.Contains(root, StringComparison.OrdinalIgnoreCase);
                var matchesPath = !string.IsNullOrWhiteSpace(includePath) && blockText.Contains(includePath, StringComparison.OrdinalIgnoreCase);
                if (matchesId || matchesRoot || matchesPath)
                {
                    continue;
                }

                output.AddRange(block);
                continue;
            }

            output.Add(line);
        }

        return string.Join(Environment.NewLine, output).TrimEnd() + Environment.NewLine;
    }

    private static string? FindGitRepository(string rootFolder, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(rootFolder) || !Directory.Exists(rootFolder)) return null;
        if (Directory.Exists(Path.Combine(rootFolder, ".git")) || File.Exists(Path.Combine(rootFolder, ".git"))) return rootFolder;

        try
        {
            const int maxDirectoriesToScan = 500;
            var queue = new Queue<(string Path, int Depth)>();
            queue.Enqueue((rootFolder, 0));
            var scanned = 0;
            while (queue.Count > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                scanned++;
                if (scanned > maxDirectoriesToScan) return null;

                var current = queue.Dequeue();
                if (current.Depth >= 2) continue;
                foreach (var dir in Directory.EnumerateDirectories(current.Path))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var name = Path.GetFileName(dir);
                    if (name.Equals(".git", StringComparison.OrdinalIgnoreCase)) return current.Path;
                    if (name.Equals("node_modules", StringComparison.OrdinalIgnoreCase)
                        || name.Equals("bin", StringComparison.OrdinalIgnoreCase)
                        || name.Equals("obj", StringComparison.OrdinalIgnoreCase)
                        || name.Equals(".vs", StringComparison.OrdinalIgnoreCase)
                        || name.Equals(".git", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (Directory.Exists(Path.Combine(dir, ".git")) || File.Exists(Path.Combine(dir, ".git"))) return dir;
                    queue.Enqueue((dir, current.Depth + 1));
                }
            }
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
        catch (IOException)
        {
            return null;
        }

        return null;
    }

    private static string EnsureTrailingSlash(string path)
    {
        var trimmed = path.Trim().TrimEnd('\\', '/') + "/";
        return trimmed;
    }

    private static string NormalizeGitPath(string path) => path.Replace('\\', '/');

    private static string EscapeGitConfigValue(string value)
    {
        return value.Replace("\r", "", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal);
    }
}

public sealed record ApplyResult(string ProfileGitConfigPath, string BackupPath);

public sealed record VerificationResult(bool IsSuccess, string? RepositoryPath, string Message);
