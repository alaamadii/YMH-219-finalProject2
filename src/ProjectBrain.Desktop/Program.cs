using DevExpress.XtraEditors;
using ProjectBrain.Desktop.Ui;

namespace ProjectBrain.Desktop;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        UiTheme.InitializeDevExpress();
        try
        {
            using var services = DesktopServices.CreateAsync().GetAwaiter().GetResult();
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
