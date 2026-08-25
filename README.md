# Git Profile Manager for Nghia

Portable Windows tool for managing multiple Git identities by folder using Git `includeIf`.

The main use case:

- Repositories under `D:\projects\my-github` use Nghia's personal GitHub identity.
- The existing global/company Git identity remains untouched.
- Settings are stored next to the EXE in `config\profiles.json`.
- Generated Git profile configs are stored next to the EXE in `config\git\*.gitconfig`.
- No password or PAT is stored.

## Features

- Add, edit, and delete Git identity profiles.
- Profile fields:
  - Profile Name
  - Root Folder
  - Git `user.name`
  - Git `user.email`
  - Authentication mode: SSH or None
  - SSH private key path
  - Optional SSH host and port
- Apply selected profile or apply all profiles.
- Backup `~/.gitconfig` before every write.
- Avoid duplicate managed `includeIf` blocks.
- Verify a profile with:
  - `git config --show-origin --get user.email` inside a repo under the selected root folder, when one is found.
  - Generated config and include rule checks when no repo exists yet.
- Test SSH with `ssh -T`; GitHub's usual success message is treated as success even when the exit code is non-zero.
- Open the portable config folder.
- View Git/SSH status.

## How It Works

When a profile is applied, the app writes a generated config like:

```ini
[user]
    name = Nghia Nguyen
    email = nghia@example.com

[core]
    sshCommand = ssh -i "C:\Users\nghia\.ssh\id_ed25519" -o IdentitiesOnly=yes
```

Then it updates the user's `~/.gitconfig` with a managed block:

```ini
# Git Profile Manager: <profile-id> (GitHub Personal)
[includeIf "gitdir/i:D:/projects/my-github/"]
    path = C:/path/to/GitProfileManager/config/git/GitHub-Personal-xxxxxxxx.gitconfig
# /Git Profile Manager: <profile-id>
```

Git for Windows accepts `/` in paths. The `gitdir/i:` condition is case-insensitive, which is useful on Windows.

## Portable Behavior

The app stores portable settings next to the EXE:

```text
GitProfileManager.exe
config/
  profiles.json
  git/
    <profile>.gitconfig
  backups/
    .gitconfig.<timestamp>.bak
```

If you move the app to another folder or another machine, run **Apply all**. The app regenerates profile config paths and updates `~/.gitconfig` to point at the new absolute location.

## Build

Requirements:

- Windows x64
- .NET 8 SDK with Windows Desktop workload

Build and publish a portable single-file EXE:

```powershell
.\build-publish.ps1
```

The build script checks for a .NET 8 SDK. If it is missing, it tries to download a local SDK into `.tools\dotnet`. If the download is blocked, install the SDK manually from Microsoft's .NET 8 download page and run the script again.

See [BUILD.md](BUILD.md) for the full build notes.

Equivalent command:

```powershell
dotnet publish .\src\GitProfileManager\GitProfileManager.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:PublishReadyToRun=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o .\publish
```

The EXE will be created in:

```text
publish\GitProfileManager.exe
```

## Recommended Profile for Nghia

Create or edit a profile:

- Profile Name: `GitHub Personal`
- Root Folder: `D:\projects\my-github`
- Git user.name: `Nghia Nguyen`
- Git user.email: your GitHub commit email
- Authentication: `Ssh`
- SSH private key path: for example `C:\Users\nghia\.ssh\id_ed25519`
- SSH host: `github.com`
- SSH port: leave `0` unless you use a custom SSH port

Click **Apply selected**.

Then click **Verify**. If a Git repo exists under the root folder, the app checks which config Git actually reads.

Click **Test SSH** to check SSH auth against GitHub.

## Safety Notes

- The app only manages `includeIf` blocks that it marks with `# Git Profile Manager`.
- It does not change repository remote URLs.
- It does not overwrite your company/global identity.
- It creates a backup before changing `~/.gitconfig`.
- To remove a profile safely, use **Delete** in the app; this removes its managed include rule.

## Manual Check

Inside a repo under `D:\projects\my-github`:

```powershell
git config --show-origin --get user.email
git config --show-origin --get user.name
```

Inside a company repo outside that folder:

```powershell
git config --show-origin --get user.email
git config --show-origin --get user.name
```

The first repo should show the generated profile config. The company repo should continue using your normal global/company config.
