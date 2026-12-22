namespace ProjectBrain.Setup;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        var captureIdx = Array.IndexOf(args, "--capture-dir");
        if (captureIdx >= 0 && captureIdx + 1 < args.Length)
        {
            SetupWizardForm.CaptureAllSteps(args[captureIdx + 1]);
            return;
        }

        using var form = new SetupWizardForm();
        Application.Run(form);
    }
}
