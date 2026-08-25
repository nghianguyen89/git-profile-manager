using GitProfileManager.Services;

namespace GitProfileManager;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm(new AppPaths(), new ProfileStore(), new GitProfileService(), new ProcessRunner()));
    }
}
