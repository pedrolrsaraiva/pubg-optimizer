using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace PubgOptimizer
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            AppPaths.EnsureCreated();

            bool autoRun = args.Any(delegate(string value) { return string.Equals(value, "--run", StringComparison.OrdinalIgnoreCase); });
            bool recoveryOnly = args.Any(delegate(string value) { return string.Equals(value, "--recover", StringComparison.OrdinalIgnoreCase); });

            bool mutexOwned = false;
            using (Mutex mutex = new Mutex(false, "Local\\PUBGOptimizer_App_SingleInstance"))
            {
                try { mutexOwned = mutex.WaitOne(autoRun || recoveryOnly ? 7000 : 0, false); }
                catch (AbandonedMutexException) { mutexOwned = true; }

                if (!mutexOwned)
                {
                    MessageBox.Show("O PUBG Optimizer já está aberto.", "PUBG Optimizer", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                AppLogger logger = new AppLogger();
                Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs eventArgs)
                {
                    logger.Write("Erro não tratado: " + eventArgs.Exception);
                    MessageBox.Show(eventArgs.Exception.Message, "Erro inesperado", MessageBoxButtons.OK, MessageBoxIcon.Error);
                };

                try
                {
                    if (!HandleInterruptedSession(logger, recoveryOnly)) return;
                    AppConfig config = JsonStorage.LoadConfig();
                    Application.Run(new MainForm(config, logger, autoRun));
                }
                catch (Exception ex)
                {
                    logger.Write("Falha fatal: " + ex);
                    MessageBox.Show(ex.Message, "PUBG Optimizer", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                finally
                {
                    if (mutexOwned) try { mutex.ReleaseMutex(); } catch { }
                }
            }
        }

        private static bool HandleInterruptedSession(AppLogger logger, bool recoveryOnly)
        {
            SessionState interrupted = JsonStorage.LoadSession();
            if (interrupted == null) return true;

            bool requiresAdmin = interrupted.ChangedServices != null && interrupted.ChangedServices.Count > 0;
            if (!recoveryOnly)
            {
                string gameWarning = SystemOperations.IsGameRunning()
                    ? "\n\nO PUBG ainda parece estar aberto. Restaurar agora pode desfazer as otimizações durante o jogo."
                    : string.Empty;
                DialogResult answer = MessageBox.Show(
                    "Foi encontrada uma sessão anterior que não terminou corretamente. Deseja restaurar agora a resolução, os serviços e o plano de energia?" + gameWarning,
                    "Recuperação de sessão",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);
                if (answer != DialogResult.Yes) return true;
            }

            if (requiresAdmin && !SystemOperations.IsAdministrator())
            {
                try
                {
                    ProcessStartInfo info = new ProcessStartInfo(Application.ExecutablePath, "--recover")
                    {
                        UseShellExecute = true,
                        Verb = "runas",
                        WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory
                    };
                    Process.Start(info);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Não foi possível iniciar a recuperação como administrador.\n\n" + ex.Message, "PUBG Optimizer", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                return false;
            }

            logger.Write("Restaurando sessão interrompida iniciada em " + interrupted.StartedAt + ".");
            bool success = OptimizationSession.RestoreInterruptedSession(logger);
            MessageBox.Show(
                success ? "A sessão anterior foi restaurada com sucesso." : "A restauração não foi concluída. Consulte o log e verifique o Windows manualmente.",
                "Recuperação de sessão",
                MessageBoxButtons.OK,
                success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            return true;
        }
    }
}
