namespace OpenBench;

// entry point
internal static class Program
{
    // splash time (ms)
    public const int SplashDuration = 2500;

    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if (SplashDuration > 0) Application.Run(new SplashForm(SplashDuration));
        Application.Run(new MainForm(args.Length > 0 ? args[0] : null));
    }
}
