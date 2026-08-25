using System.Diagnostics;
using GitProfileManager.Models;
using GitProfileManager.Services;

namespace GitProfileManager;

public sealed class MainForm : Form
{
    private readonly AppPaths _paths;
    private readonly ProfileStore _store;
    private readonly GitProfileService _gitProfileService;
    private readonly ProcessRunner _runner;
    private AppSettings _settings = new();
    private GitProfile? _selectedProfile;
    private bool _isBusy;

    private readonly ListBox _profileList = new();
    private readonly TextBox _profileName = new();
    private readonly TextBox _rootFolder = new();
    private readonly TextBox _userName = new();
    private readonly TextBox _userEmail = new();
    private readonly ComboBox _authMode = new();
    private readonly TextBox _sshKeyPath = new();
    private readonly TextBox _sshHost = new();
    private readonly NumericUpDown _sshPort = new();
    private readonly TextBox _log = new();
    private readonly Label _status = new();

    public MainForm(AppPaths paths, ProfileStore store, GitProfileService gitProfileService, ProcessRunner runner)
    {
        _paths = paths;
        _store = store;
        _gitProfileService = gitProfileService;
        _runner = runner;

        Text = "Git Profile Manager for Nghia";
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 9F);
        Width = 1180;
        Height = 820;
        MinimumSize = new Size(1060, 740);
        StartPosition = FormStartPosition.CenterScreen;
        var extractedIcon = Icon.ExtractAssociatedIcon(Environment.ProcessPath ?? Application.ExecutablePath);
        if (extractedIcon != null)
        {
            Icon = extractedIcon;
        }

        BuildUi();
        LoadSettings();
        _ = RefreshToolStatusAsync();
    }

    private void BuildUi()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(12)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 170));
        Controls.Add(root);

        var header = new Label
        {
            Text = "Git Profile Manager - quản lý Git identity theo thư mục bằng includeIf",
            Dock = DockStyle.Fill,
            Font = new Font(Font.FontFamily, 12, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };
        root.Controls.Add(header, 0, 0);

        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 300));
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(content, 0, 1);

        BuildProfileList(content);
        BuildEditor(content);

        _log.Dock = DockStyle.Fill;
        _log.Multiline = true;
        _log.ScrollBars = ScrollBars.Vertical;
        _log.ReadOnly = true;
        _log.Font = new Font("Consolas", 9);
        root.Controls.Add(_log, 0, 2);
    }

    private void BuildProfileList(TableLayoutPanel parent)
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 6,
            ColumnCount = 1,
            Margin = new Padding(0, 0, 14, 0),
            Padding = Padding.Empty
        };
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        for (var i = 0; i < 5; i++)
        {
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        }

        parent.Controls.Add(panel, 0, 0);

        _profileList.Dock = DockStyle.Fill;
        _profileList.DisplayMember = nameof(GitProfile.ProfileName);
        _profileList.HorizontalScrollbar = true;
        _profileList.SelectedIndexChanged += (_, _) => SelectProfile(_profileList.SelectedItem as GitProfile);
        panel.Controls.Add(_profileList, 0, 0);

        panel.Controls.Add(Button("Add", (_, _) => AddProfile()), 0, 1);
        panel.Controls.Add(Button("Save", (_, _) => SaveCurrentProfile()), 0, 2);
        panel.Controls.Add(Button("Delete", (_, _) => DeleteCurrentProfile()), 0, 3);
        panel.Controls.Add(Button("Status", (_, _) => ShowStatus()), 0, 4);
        panel.Controls.Add(Button("Open config folder", (_, _) => OpenConfigFolder()), 0, 5);
    }

    private void BuildEditor(TableLayoutPanel parent)
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 12,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        for (var i = 0; i < 8; i++)
        {
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        }

        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        parent.Controls.Add(panel, 1, 0);

        AddField(panel, 0, "Profile Name / Tên", _profileName);
        AddField(panel, 1, "Root Folder / Thư mục gốc", _rootFolder, Button("Browse", (_, _) => BrowseFolder()));
        AddField(panel, 2, "Git user.name", _userName);
        AddField(panel, 3, "Git user.email", _userEmail);

        _authMode.DropDownStyle = ComboBoxStyle.DropDownList;
        _authMode.Items.AddRange(Enum.GetNames<AuthenticationMode>());
        AddField(panel, 4, "Authentication", _authMode);
        AddField(panel, 5, "SSH private key", _sshKeyPath, Button("Browse", (_, _) => BrowseKey()));
        AddField(panel, 6, "SSH host", _sshHost);

        _sshPort.Minimum = 0;
        _sshPort.Maximum = 65535;
        _sshPort.ThousandsSeparator = false;
        AddField(panel, 7, "SSH port (0 = default)", _sshPort);

        var actions = ButtonGrid(5);
        actions.Padding = new Padding(0, 8, 0, 8);
        actions.Controls.Add(Button("Apply selected", (_, _) => ApplySelected()), 0, 0);
        actions.Controls.Add(Button("Apply all", (_, _) => ApplyAll()), 1, 0);
        actions.Controls.Add(Button("Verify", async (_, _) => await VerifySelectedAsync()), 2, 0);
        actions.Controls.Add(Button("Test SSH", async (_, _) => await TestSshSelectedAsync()), 3, 0);
        actions.Controls.Add(Button("Clear log", (_, _) => _log.Clear()), 4, 0);
        panel.Controls.Add(actions, 1, 8);
        panel.SetColumnSpan(actions, 2);

        _status.Dock = DockStyle.Fill;
        _status.TextAlign = ContentAlignment.MiddleLeft;
        _status.ForeColor = Color.DimGray;
        panel.Controls.Add(_status, 1, 9);
        panel.SetColumnSpan(_status, 2);

        var note = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Tool không lưu password/PAT và không tự đổi remote URL của repo.",
            ForeColor = Color.DimGray,
            TextAlign = ContentAlignment.MiddleLeft
        };
        panel.Controls.Add(note, 1, 10);
        panel.SetColumnSpan(note, 2);
    }

    private static void AddField(TableLayoutPanel panel, int row, string labelText, Control editor, Control? button = null)
    {
        var label = new Label { Text = labelText, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        editor.Dock = DockStyle.Fill;
        editor.Margin = new Padding(4, 6, 4, 6);
        label.Margin = new Padding(4, 4, 4, 4);
        panel.Controls.Add(label, 0, row);
        panel.Controls.Add(editor, 1, row);
        if (button != null)
        {
            button.Dock = DockStyle.Fill;
            button.Margin = new Padding(4, 6, 4, 6);
            panel.Controls.Add(button, 2, row);
        }
    }

    private static Button Button(string text, EventHandler handler)
    {
        var button = new Button
        {
            Text = text,
            AutoSize = false,
            Width = Math.Max(92, text.Length * 8 + 28),
            Height = 32,
            Dock = DockStyle.Fill,
            Margin = new Padding(4)
        };
        button.Click += handler;
        return button;
    }

    private static TableLayoutPanel ButtonGrid(int columns)
    {
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = columns,
            RowCount = 1,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        for (var i = 0; i < columns; i++)
        {
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / columns));
        }

        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        return grid;
    }

    private void LoadSettings()
    {
        _settings = _store.Load(_paths);
        if (_settings.Profiles.Count == 0)
        {
            _settings.Profiles.Add(new GitProfile
            {
                ProfileName = "GitHub Personal",
                RootFolder = @"D:\projects\my-github",
                UserName = "Nghia Nguyen",
                UserEmail = "your-github-email@example.com",
                Authentication = AuthenticationMode.Ssh,
                SshHost = "github.com"
            });
            _store.Save(_paths, _settings);
        }

        RefreshProfileList();
        if (_settings.Profiles.Count > 0)
        {
            _profileList.SelectedIndex = 0;
        }
    }

    private void RefreshProfileList()
    {
        _profileList.DataSource = null;
        _profileList.DataSource = _settings.Profiles;
        _profileList.DisplayMember = nameof(GitProfile.ProfileName);
    }

    private void SelectProfile(GitProfile? profile)
    {
        _selectedProfile = profile;
        if (profile == null) return;
        _profileName.Text = profile.ProfileName;
        _rootFolder.Text = profile.RootFolder;
        _userName.Text = profile.UserName;
        _userEmail.Text = profile.UserEmail;
        _authMode.SelectedItem = profile.Authentication.ToString();
        _sshKeyPath.Text = profile.SshPrivateKeyPath;
        _sshHost.Text = profile.SshHost;
        _sshPort.Value = profile.SshPort is > 0 ? profile.SshPort.Value : 0;
        _status.Text = profile.LastAppliedAt.HasValue ? $"Last applied: {profile.LastAppliedAt:g}" : "Not applied yet.";
    }

    private void AddProfile()
    {
        var profile = new GitProfile
        {
            ProfileName = "New Profile",
            SshHost = "github.com",
            Authentication = AuthenticationMode.Ssh
        };
        _settings.Profiles.Add(profile);
        _store.Save(_paths, _settings);
        RefreshProfileList();
        _profileList.SelectedItem = profile;
    }

    private bool SaveCurrentProfile()
    {
        if (_selectedProfile == null) return false;
        _selectedProfile.ProfileName = _profileName.Text.Trim();
        _selectedProfile.RootFolder = _rootFolder.Text.Trim();
        _selectedProfile.UserName = _userName.Text.Trim();
        _selectedProfile.UserEmail = _userEmail.Text.Trim();
        _selectedProfile.Authentication = Enum.TryParse<AuthenticationMode>(_authMode.SelectedItem?.ToString(), out var mode) ? mode : AuthenticationMode.Ssh;
        _selectedProfile.SshPrivateKeyPath = _sshKeyPath.Text.Trim();
        _selectedProfile.SshHost = string.IsNullOrWhiteSpace(_sshHost.Text) ? "github.com" : _sshHost.Text.Trim();
        _selectedProfile.SshPort = _sshPort.Value > 0 ? (int)_sshPort.Value : null;
        _store.Save(_paths, _settings);
        RefreshProfileList();
        _profileList.SelectedItem = _selectedProfile;
        Log("Saved profile.");
        return true;
    }

    private void DeleteCurrentProfile()
    {
        if (_selectedProfile == null) return;
        var result = MessageBox.Show($"Delete profile '{_selectedProfile.ProfileName}' and remove its managed includeIf rule?", "Confirm delete", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (result != DialogResult.Yes) return;

        try
        {
            _gitProfileService.RemoveProfile(_paths, _selectedProfile);
            _settings.Profiles.Remove(_selectedProfile);
            _store.Save(_paths, _settings);
            _selectedProfile = null;
            RefreshProfileList();
            Log("Profile deleted and managed include rule removed.");
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void ApplySelected()
    {
        if (_selectedProfile == null || !SaveCurrentProfile()) return;
        try
        {
            var result = _gitProfileService.ApplyProfile(_paths, _selectedProfile);
            _store.Save(_paths, _settings);
            Log($"Applied profile: {_selectedProfile.ProfileName}");
            Log($"Profile config: {result.ProfileGitConfigPath}");
            Log($"Backup: {result.BackupPath}");
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void ApplyAll()
    {
        if (_selectedProfile != null) SaveCurrentProfile();
        foreach (var profile in _settings.Profiles)
        {
            try
            {
                var result = _gitProfileService.ApplyProfile(_paths, profile);
                Log($"Applied: {profile.ProfileName}");
                Log($"  config: {result.ProfileGitConfigPath}");
            }
            catch (Exception ex)
            {
                Log($"Failed: {profile.ProfileName} - {ex.Message}");
            }
        }

        _store.Save(_paths, _settings);
    }

    private async Task VerifySelectedAsync()
    {
        if (_selectedProfile == null || !SaveCurrentProfile()) return;
        SetBusy(true, "Verifying profile...");
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            var result = await _gitProfileService.VerifyProfileAsync(_paths, _selectedProfile, _runner, timeout.Token);
            Log(result.IsSuccess ? "Verify OK" : "Verify needs attention");
            if (!string.IsNullOrWhiteSpace(result.RepositoryPath)) Log($"Repo: {result.RepositoryPath}");
            Log(result.Message);
        }
        catch (OperationCanceledException)
        {
            Log("Verify timed out. Root folder may be large or inaccessible.");
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async Task TestSshSelectedAsync()
    {
        if (_selectedProfile == null || !SaveCurrentProfile()) return;
        SetBusy(true, "Testing SSH...");
        try
        {
            Log("Testing SSH...");
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            var result = await _gitProfileService.TestSshAsync(_selectedProfile, _runner, timeout.Token);
            Log(result.IsSuccess ? "SSH test OK" : "SSH test needs attention");
            Log(result.Message);
        }
        catch (OperationCanceledException)
        {
            Log("SSH test timed out.");
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async Task RefreshToolStatusAsync()
    {
        try
        {
            var git = await _runner.RunAsync("git", "--version");
            var ssh = await _runner.RunAsync("ssh", "-V");
            Log(git.CombinedOutput.Trim());
            Log(ssh.CombinedOutput.Trim());
        }
        catch (Exception ex)
        {
            Log("Could not read Git/SSH status: " + ex.Message);
        }
    }

    private void ShowStatus()
    {
        try
        {
            Log(_gitProfileService.GetStatus(_paths));
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void BrowseFolder()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "Select root folder for this Git identity",
            SelectedPath = Directory.Exists(_rootFolder.Text) ? _rootFolder.Text : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _rootFolder.Text = dialog.SelectedPath;
        }
    }

    private void BrowseKey()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Select SSH private key",
            Filter = "SSH keys|id_*;*.pem;*.key|All files|*.*",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _sshKeyPath.Text = dialog.FileName;
        }
    }

    private void OpenConfigFolder()
    {
        _paths.EnsureDirectories();
        Process.Start(new ProcessStartInfo
        {
            FileName = _paths.ConfigDirectory,
            UseShellExecute = true
        });
    }

    private void Log(string message)
    {
        if (string.IsNullOrWhiteSpace(message)) return;
        _log.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
    }

    private void SetBusy(bool isBusy, string? message = null)
    {
        _isBusy = isBusy;
        Cursor = isBusy ? Cursors.WaitCursor : Cursors.Default;
        if (!string.IsNullOrWhiteSpace(message))
        {
            _status.Text = message;
            Log(message);
        }
        else if (!isBusy && _selectedProfile != null)
        {
            _status.Text = _selectedProfile.LastAppliedAt.HasValue ? $"Last applied: {_selectedProfile.LastAppliedAt:g}" : "Not applied yet.";
        }

        foreach (var button in GetAllControls(this).OfType<Button>())
        {
            button.Enabled = !isBusy;
        }
    }

    private static IEnumerable<Control> GetAllControls(Control root)
    {
        foreach (Control child in root.Controls)
        {
            yield return child;
            foreach (var grandChild in GetAllControls(child))
            {
                yield return grandChild;
            }
        }
    }

    private void ShowError(Exception ex)
    {
        Log("Error: " + ex.Message);
        MessageBox.Show(this, ex.Message, "Git Profile Manager", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
