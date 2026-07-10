using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text.RegularExpressions;
using System.Threading;

namespace PubgOptimizer
{
    public static class SystemOperations
    {
        private const string HighPerformanceGuid = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
        private const string BalancedGuid = "381b4222-f694-41f0-9685-ff5bb260df2e";
        private const string PowerSaverGuid = "a1841308-3541-4fab-bc81-f71556f20b4a";

        public static bool IsAdministrator()
        {
            WindowsIdentity identity = WindowsIdentity.GetCurrent();
            WindowsPrincipal principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }

        public static string GetActivePowerPlanGuid()
        {
            string output = RunAndCapture("powercfg.exe", "/getactivescheme");
            Match match = Regex.Match(output ?? string.Empty, "[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}");
            return match.Success ? match.Value : null;
        }

        public static bool TryEnableHighPerformance(string currentPlanGuid, AppLogger logger)
        {
            if (string.Equals(currentPlanGuid, HighPerformanceGuid, StringComparison.OrdinalIgnoreCase))
            {
                logger.Write("O plano Alto Desempenho já estava ativo.");
                return false;
            }
            if (!string.Equals(currentPlanGuid, BalancedGuid, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(currentPlanGuid, PowerSaverGuid, StringComparison.OrdinalIgnoreCase))
            {
                logger.Write("O plano atual já é personalizado/de desempenho; ele foi mantido.");
                return false;
            }

            int code = Run("powercfg.exe", "/setactive " + HighPerformanceGuid);
            if (code == 0)
            {
                logger.Write("Plano de energia Alto Desempenho ativado temporariamente.");
                return true;
            }
            logger.Write("Não foi possível ativar o plano Alto Desempenho; o plano atual foi mantido.");
            return false;
        }

        public static void RestorePowerPlan(string guid, AppLogger logger)
        {
            if (string.IsNullOrWhiteSpace(guid)) return;
            if (Run("powercfg.exe", "/setactive " + guid) == 0)
                logger.Write("Plano de energia original restaurado.");
            else
                logger.Write("Não foi possível restaurar o plano de energia original.");
        }

        public static string StopServiceTemporarily(string serviceName, AppLogger logger)
        {
            using (ServiceController service = new ServiceController(serviceName))
            {
                ServiceControllerStatus original = service.Status;
                if (original == ServiceControllerStatus.Stopped)
                {
                    logger.Write("Serviço " + serviceName + " já estava parado; nenhuma alteração foi feita.");
                    return original.ToString();
                }

                if (service.CanStop)
                {
                    service.Stop();
                    service.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(20));
                    logger.Write("Serviço " + serviceName + " pausado durante a sessão.");
                }
                else
                {
                    throw new InvalidOperationException("O serviço " + serviceName + " não aceita parada neste momento.");
                }
                return original.ToString();
            }
        }

        public static string GetServiceState(string serviceName)
        {
            using (ServiceController service = new ServiceController(serviceName))
                return service.Status.ToString();
        }

        public static void RestoreService(string serviceName, string originalState, AppLogger logger)
        {
            if (!string.Equals(originalState, ServiceControllerStatus.Running.ToString(), StringComparison.OrdinalIgnoreCase))
                return;

            using (ServiceController service = new ServiceController(serviceName))
            {
                if (service.Status != ServiceControllerStatus.Running)
                {
                    service.Start();
                    service.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(20));
                }
            }
            logger.Write("Serviço " + serviceName + " restaurado.");
        }

        public static int CloseBackgroundProcesses(IEnumerable<string> names, AppLogger logger)
        {
            int closed = 0;
            foreach (string name in names)
            {
                Process[] processes;
                try { processes = Process.GetProcessesByName(name); }
                catch { continue; }

                foreach (Process process in processes)
                {
                    using (process)
                    {
                        try
                        {
                            int id = process.Id;
                            string processName = process.ProcessName;
                            process.Kill();
                            closed++;
                            logger.Write(string.Format("Processo de fundo fechado: {0} (PID {1}).", processName, id));
                        }
                        catch (Exception ex)
                        {
                            logger.Write("Não foi possível fechar " + name + ": " + ex.Message);
                        }
                    }
                }
            }
            return closed;
        }

        public static Process FindMainGameProcess()
        {
            Process[] candidates = Process.GetProcessesByName("TslGame");
            if (candidates.Length == 0) return null;
            return candidates.OrderByDescending(GetWorkingSetSafely).FirstOrDefault();
        }

        public static void SetGamePriority(Process game, AppLogger logger)
        {
            try
            {
                game.PriorityClass = ProcessPriorityClass.High;
                logger.Write("Prioridade Alta aplicada ao processo principal (PID " + game.Id + ").");
            }
            catch (Exception ex) { logger.Write("Não foi possível definir a prioridade: " + ex.Message); }
        }

        public static void CloseSmallGameProcesses(Process mainGame, AppLogger logger)
        {
            int mainId = mainGame.Id;
            IEnumerable<Process> candidates = Process.GetProcessesByName("TslGame")
                .Where(delegate(Process process) { return process.Id != mainId; })
                .OrderBy(GetWorkingSetSafely)
                .Take(2);

            foreach (Process process in candidates)
            {
                using (process)
                {
                    try
                    {
                        int id = process.Id;
                        long kb = GetWorkingSetSafely(process) / 1024L;
                        process.Kill();
                        logger.Write(string.Format("Modo agressivo: subprocesso TslGame PID {0} ({1} KB) fechado.", id, kb));
                    }
                    catch (Exception ex) { logger.Write("Falha no modo agressivo: " + ex.Message); }
                }
            }
        }

        public static bool IsGameRunning()
        {
            try { return Process.GetProcessesByName("TslGame").Length > 0; }
            catch { return false; }
        }

        public static void LaunchGame()
        {
            ProcessStartInfo startInfo = new ProcessStartInfo("steam://rungameid/578080");
            startInfo.UseShellExecute = true;
            Process.Start(startInfo);
        }

        private static long GetWorkingSetSafely(Process process)
        {
            try { return process.WorkingSet64; }
            catch { return 0; }
        }

        private static int Run(string fileName, string arguments)
        {
            using (Process process = new Process())
            {
                process.StartInfo = new ProcessStartInfo(fileName, arguments)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                process.Start();
                process.WaitForExit(10000);
                return process.HasExited ? process.ExitCode : -1;
            }
        }

        private static string RunAndCapture(string fileName, string arguments)
        {
            using (Process process = new Process())
            {
                process.StartInfo = new ProcessStartInfo(fileName, arguments)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                process.Start();
                string output = process.StandardOutput.ReadToEnd();
                process.WaitForExit(10000);
                return output;
            }
        }
    }
}
