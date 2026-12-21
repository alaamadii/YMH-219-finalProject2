using DevExpress.XtraEditors;
using ProjectBrain.Desktop.Ui;

namespace ProjectBrain.Desktop;

internal static class Program
{
    internal static string? ProfilePath(string[] args)
    {
        if (args.Length == 0 || args[0] != "--qa-profile") return null;
        if (args.Length != 2 || !Guid.TryParseExact(args[1], "N", out var id))
            throw new ArgumentException("A temporary QA profile requires a unique identifier.", nameof(args));
        return Path.Combine(Path.GetTempPath(), $"projectbrain-qa-{id:N}", "workspace.db");
    }

    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        UiTheme.InitializeDevExpress();
        try
        {
            using var services = DesktopServices.CreateAsync(ProfilePath(args)).GetAwaiter().GetResult();
            System.Windows.Forms.Application.Run(new MainForm(services));
        }
        catch (Exception)
        {
            XtraMessageBox.Show(
                "Project Brain Lite could not start. Check access to your local application data and restart. " +
                "If the problem continues, preserve your database and contact support.",
                "Project Brain Lite startup error",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }
}
