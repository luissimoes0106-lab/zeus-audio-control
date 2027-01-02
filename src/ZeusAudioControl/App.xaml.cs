using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace ZeusAudioControl;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        // 0.14.3: UCEERR_RENDERTHREADFAILURE (0x88980406) no PC do Luis apos
        // 0.14.2 — thread de renderizacao WPF/GPU morria ao mostrar a janela.
        // Renderizacao por software elimina essa classe de crash; app e leve.
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        DispatcherUnhandledException += (_, args) =>
        {
            LogCrash(args.Exception);
            MessageBox.Show("O ZEUS encontrou um erro e precisa fechar. O registro ficou em AppData\\Local\\ZeusAudioControl\\Beta07\\crash.log",
                "ZEUS Audio Control", MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
            Shutdown(1);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            LogCrash(args.ExceptionObject as Exception);
        base.OnStartup(e);
        if (!e.Args.Contains("--ui-smoke", StringComparer.Ordinal))
            new SplashScreen("ZEUS-Logo.png").Show(autoClose: true, topMost: false);
        if (e.Args.Contains("--ui-smoke", StringComparer.Ordinal))
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ContextIdle, () =>
            {
                try
                {
                    if (MainWindow is not ZeusAudioControl.MainWindow window)
                        throw new InvalidOperationException("Main window is unavailable.");
                    window.VerifyLayout();
                    Shutdown(0);
                }
                catch (Exception error)
                {
                    var profile = Environment.GetEnvironmentVariable("ZEUS_UI_SMOKE_PROFILE");
                    if (profile is not null)
                    {
                        System.IO.Directory.CreateDirectory(profile);
                        System.IO.File.WriteAllText(System.IO.Path.Combine(profile, "failure.txt"), error.ToString());
                    }
                    Shutdown(1);
                }
            });
    }

    private static void LogCrash(Exception? error)
    {
        try
        {
            var dir = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ZeusAudioControl", "Beta07");
            System.IO.Directory.CreateDirectory(dir);
            System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "crash.log"),
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {error}\n\n");
        }
        catch { /* log nao pode derrubar o app */ }
    }
}
