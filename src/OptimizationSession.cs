using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace PubgOptimizer
{
    public sealed class OptimizationSession
    {
        private readonly AppConfig config;
        private readonly AppLogger logger;
        private SessionState state;

        public event Action<string> StatusChanged;
        public event Action<string, string> NotificationRequested;

        public OptimizationSession(AppConfig config, AppLogger logger)
        {
            this.config = config;
            this.logger = logger;
        }

        public async Task RunAsync(CancellationToken cancellationToken)
        {
            state = new SessionState();
            DisplayMode original = NativeDisplay.GetCurrentMode();
            state.OriginalWidth = original.Width;
            state.OriginalHeight = original.Height;
            state.OriginalFrequencyHz = original.FrequencyHz;
            JsonStorage.SaveSession(state);
            logger.Write("Sessão iniciada. Estado original: " + original + ".");

            try
            {
                SetStatus("Aplicando otimizações...");
                await Task.Run(delegate { ApplyOptimizations(); }, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();

                logger.Write("Abrindo PUBG pela Steam.");
                Notify("PUBG Optimizer", "Abrindo o PUBG pela Steam...");
                SystemOperations.LaunchGame();

                SetStatus("Aguardando o PUBG iniciar...");
                Process game = await WaitForGameAsync(TimeSpan.FromMinutes(3), cancellationToken);
                if (game == null) throw new TimeoutException("O PUBG não foi detectado em até 3 minutos.");

                logger.Write("PUBG detectado. Aplicando resolução selecionada.");
                DisplayMode requested = new DisplayMode(config.Width, config.Height, config.FrequencyHz);
                string displayError;
                state.ResolutionChanged = true;
                JsonStorage.SaveSession(state);
                if (NativeDisplay.TryApplyTemporary(requested, out displayError))
                {
                    logger.Write("Modo de vídeo temporário aplicado: " + requested + ".");
                    Notify("PUBG detectado", "Resolução alterada para " + requested + ".");
                }
                else
                {
                    state.ResolutionChanged = false;
                    JsonStorage.SaveSession(state);
                    logger.Write("A resolução foi mantida: " + displayError);
                    Notify("Resolução não alterada", displayError);
                }

                SetStatus("Preparando o processo do jogo...");
                await Task.Delay(TimeSpan.FromSeconds(8), cancellationToken);
                Process mainGame = SystemOperations.FindMainGameProcess();
                if (mainGame != null)
                {
                    using (mainGame)
                    {
                        if (config.SetHighPriority) SystemOperations.SetGamePriority(mainGame, logger);
                        if (config.CloseSmallTslGameProcesses) SystemOperations.CloseSmallGameProcesses(mainGame, logger);
                    }
                }

                SetStatus("Otimizações ativas • PUBG em execução");
                await WaitForGameToExitAsync(cancellationToken);
                logger.Write("PUBG fechado.");
                Notify("PUBG fechado", "Restaurando as configurações originais...");
            }
            catch (OperationCanceledException)
            {
                logger.Write("Sessão cancelada; iniciando restauração.");
            }
            catch (Exception ex)
            {
                logger.Write("ERRO: " + ex.Message);
                Notify("Falha na sessão", ex.Message);
                throw;
            }
            finally
            {
                SetStatus("Restaurando o Windows...");
                RestoreState(state, logger);
                SetStatus("Tudo restaurado • Pronto");
            }
        }

        private void ApplyOptimizations()
        {
            if (config.UseHighPerformancePlan)
            {
                state.OriginalPowerPlanGuid = SystemOperations.GetActivePowerPlanGuid();
                state.PowerPlanChanged = true;
                JsonStorage.SaveSession(state);
                if (!SystemOperations.TryEnableHighPerformance(state.OriginalPowerPlanGuid, logger))
                {
                    state.PowerPlanChanged = false;
                    JsonStorage.SaveSession(state);
                }
            }

            if (config.CloseBackgroundProcesses)
            {
                int count = SystemOperations.CloseBackgroundProcesses(config.BackgroundProcesses, logger);
                logger.Write(count + " processo(s) de fundo fechado(s).");
            }

            if (config.PauseSysMain) PauseService("SysMain");
            if (config.PauseWindowsUpdate) PauseService("wuauserv");
        }

        private void PauseService(string serviceName)
        {
            try
            {
                string original = SystemOperations.GetServiceState(serviceName);
                state.OriginalServiceStates[serviceName] = original;
                if (!string.Equals(original, "Stopped", StringComparison.OrdinalIgnoreCase))
                    state.ChangedServices.Add(serviceName);
                JsonStorage.SaveSession(state);
                SystemOperations.StopServiceTemporarily(serviceName, logger);
            }
            catch (Exception ex) { logger.Write("Não foi possível pausar " + serviceName + ": " + ex.Message); }
        }

        private static async Task<Process> WaitForGameAsync(TimeSpan timeout, CancellationToken token)
        {
            Stopwatch watch = Stopwatch.StartNew();
            while (watch.Elapsed < timeout)
            {
                token.ThrowIfCancellationRequested();
                Process game = SystemOperations.FindMainGameProcess();
                if (game != null) return game;
                await Task.Delay(2000, token);
            }
            return null;
        }

        private static async Task WaitForGameToExitAsync(CancellationToken token)
        {
            while (SystemOperations.IsGameRunning())
            {
                token.ThrowIfCancellationRequested();
                await Task.Delay(3000, token);
            }
        }

        public static bool RestoreInterruptedSession(AppLogger logger)
        {
            SessionState interrupted = JsonStorage.LoadSession();
            if (interrupted == null) return true;
            return RestoreState(interrupted, logger);
        }

        private static bool RestoreState(SessionState stateToRestore, AppLogger logger)
        {
            bool success = true;
            if (stateToRestore == null) return true;

            if (stateToRestore.ResolutionChanged)
            {
                bool restored = false;
                DisplayMode original = new DisplayMode(
                    stateToRestore.OriginalWidth,
                    stateToRestore.OriginalHeight,
                    stateToRestore.OriginalFrequencyHz);

                for (int attempt = 1; attempt <= 3 && !restored; attempt++)
                {
                    try
                    {
                        string error;
                        NativeDisplay.TryApplyTemporary(original, out error);
                        Thread.Sleep(600);
                        DisplayMode current = NativeDisplay.GetCurrentMode();
                        restored = current.Width == original.Width &&
                                   current.Height == original.Height &&
                                   current.FrequencyHz == original.FrequencyHz;
                        if (!restored) logger.Write("Tentativa " + attempt + " de restaurar o monitor não foi confirmada.");
                    }
                    catch (Exception ex) { logger.Write("Falha ao restaurar o monitor: " + ex.Message); }
                }
                success &= restored;
                logger.Write(restored ? "Resolução e frequência originais restauradas." : "ATENÇÃO: verifique manualmente resolução e frequência.");
            }

            if (stateToRestore.ChangedServices != null && stateToRestore.OriginalServiceStates != null)
            {
                foreach (string serviceName in stateToRestore.ChangedServices)
                {
                    try
                    {
                        string originalState;
                        if (stateToRestore.OriginalServiceStates.TryGetValue(serviceName, out originalState))
                            SystemOperations.RestoreService(serviceName, originalState, logger);
                    }
                    catch (Exception ex)
                    {
                        success = false;
                        logger.Write("Não foi possível restaurar " + serviceName + ": " + ex.Message);
                    }
                }
            }

            if (stateToRestore.PowerPlanChanged)
            {
                try { SystemOperations.RestorePowerPlan(stateToRestore.OriginalPowerPlanGuid, logger); }
                catch (Exception ex) { success = false; logger.Write("Falha ao restaurar plano de energia: " + ex.Message); }
            }

            if (success) JsonStorage.ClearSession();
            else logger.Write("A sessão de recuperação foi mantida para uma nova tentativa.");
            return success;
        }

        private void SetStatus(string status)
        {
            Action<string> handler = StatusChanged;
            if (handler != null) handler(status);
        }

        private void Notify(string title, string text)
        {
            Action<string, string> handler = NotificationRequested;
            if (handler != null) handler(title, text);
        }
    }
}
