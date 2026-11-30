#nullable enable
using System;
using AF.Core.Session;
using AF.Economy;
using AF.GameFlow;
using AF.LiveOps;
using AF.Platform;

namespace AF.UI
{
    /// <summary>
    /// Enlace de Fase C en el arranque (T9 Encargos de TiTino, T11 Artesanías): construye los servicios y paneles modales
    /// sobre el perfil vivo, conecta los accesos desde el Mercado y la Bitácora, y registra el avance diario al jugar.
    /// </summary>
    public sealed partial class GameBootstrap
    {
        private DailyQuestService? _questService;
        private DailyQuestsPanel? _questsPanel;
        private CraftService? _craftService;
        private CraftsPanel? _craftsPanel;
        private ExpeditionNotebookPanel? _expeditionPanel;

        /// <summary>Servicio de Encargos diarios de TiTino (T9; tests y UI).</summary>
        public DailyQuestService? QuestService => _questService;

        /// <summary>Servicio de Artesanías (sumidero cosmético por semillas, T11; tests y UI).</summary>
        public CraftService? CraftService => _craftService;

        /// <summary>Panel modal de Encargos de TiTino (T9).</summary>
        public DailyQuestsPanel? QuestsPanel => _questsPanel;

        /// <summary>Panel modal de Artesanías (T11).</summary>
        public CraftsPanel? CraftsPanel => _craftsPanel;

        /// <summary>Panel del Cuaderno de Expedición unificado (T11).</summary>
        public ExpeditionNotebookPanel? ExpeditionPanel => _expeditionPanel;

        private void SetUpPhaseC()
        {
            if (_profile == null || _saveBatch == null || _wallet == null || _art == null)
            {
                return;
            }

            // El lote de guardado firma el perfil (integrity.hmac, B8) y lo escribe una vez por acción; el almacén crudo
            // (_profileStore) lo escribiría sin firma. Los Encargos guardan por el lote (su avance sale con el guardado del nivel);
            // las Artesanías, que gastan semillas, por su vía síncrona, como la cartera.
            IClock clock = _logbookClock ?? LaunchOptions.ClockOverride ?? SystemClock.Instance;
            _questService = new DailyQuestService(_profile, _saveBatch, _wallet, clock);
            _questsPanel = new DailyQuestsPanel(transform, _art, _questService, CloseQuests);
            _craftService = new CraftService(_profile, _saveBatch.Durable, _wallet);
            _craftsPanel = new CraftsPanel(transform, _art, _craftService, CloseCrafts);
            _craftsPanel.CraftChanged = OnCraftChanged;
            _craftsPanel.ReduceMotion = () => ReduceMotionNow;
            _expeditionPanel = new ExpeditionNotebookPanel(transform, _art, _profile, CloseExpedition);
            SyncEquippedCrafts();

            if (_market != null)
            {
                _market.CraftsRequested = OpenCrafts;
            }

            if (_logbookScreen != null)
            {
                _logbookScreen.QuestsRequested = OpenQuests;
                _logbookScreen.ExpeditionRequested = OpenExpedition;
            }

            if (_flow != null)
            {
                _flow.LevelPlayed += OnLevelPlayedQuests; // solo la campaña: el Reto tiene su propio flujo y su encargo
            }
        }

        // Victoria de campaña (dentro del lote del fin de nivel: el avance sale en esa misma escritura): WinLevels y CleanWin.
        private void OnLevelPlayedQuests(LevelPlayedInfo info)
        {
            if (_questService == null || _profile == null || !info.Won || info.Daily)
            {
                return;
            }

            _questService.RecordCampaignWin(_profile.Progress.MaxLevel, info.Clean);
        }

        // Una artesanía comprada o puesta: la canoa y las tapas en vivo, y el saldo del Mercado de debajo (observación 6 de la prueba
        // de la 1.2.0 del 2026-11-30: la píldora seguía con el saldo de antes de la compra hasta cerrar y abrir el Mercado).
        private void OnCraftChanged()
        {
            SyncEquippedCrafts();
            _market?.Refresh();
        }

        private void SyncEquippedCrafts()
        {
            AF.Presentation.CuiaView.EquippedSealLidId = _craftService?.EquippedFor(CraftCategory.SealLid);
            CapiRigView.EquippedCanoeOrnamentId = _craftService?.EquippedFor(CraftCategory.CanoeOrnament);
        }

        /// <summary>Abre el Cuaderno de Expedición unificado (T11).</summary>
        public void OpenExpedition()
        {
            _expeditionPanel?.Show();
        }

        /// <summary>Cierra el Cuaderno de Expedición.</summary>
        public void CloseExpedition()
        {
            _expeditionPanel?.Hide();
        }

        /// <summary>Abre el panel de Encargos de TiTino (T9).</summary>
        public void OpenQuests()
        {
            if (_questsPanel == null || _profile == null)
            {
                return;
            }

            _questsPanel.Show(_profile.Progress.MaxLevel);
        }

        /// <summary>Cierra el panel de Encargos de TiTino.</summary>
        public void CloseQuests()
        {
            _questsPanel?.Hide();
        }

        /// <summary>Abre el panel de Artesanías desde el Mercado (T11).</summary>
        public void OpenCrafts()
        {
            _craftsPanel?.Show();
        }

        /// <summary>Cierra el panel de Artesanías.</summary>
        public void CloseCrafts()
        {
            _craftsPanel?.Hide();
            _market?.Refresh(); // de vuelta al Mercado, con el saldo de ahora (Refresh no hace nada si el Mercado no está abierto)
        }

        // El latido de «Te faltan {n} semillas» en Artesanías (desde TickMarket, cada fotograma con el juego en marcha).
        private void TickCrafts(float dtMs)
        {
            if (_craftsPanel != null && _craftsPanel.Visible)
            {
                _craftsPanel.Tick(dtMs);
            }
        }

        /// <summary>
        /// Un vertido (GameScreen, antes del guardado del nivel que lo sigue): <c>MakePours</c> y, en la campaña, <c>SealCuias</c>
        /// con las cuias que selló. Sin asignaciones.
        /// </summary>
        internal void RecordQuestPour(in PourResult pour, bool daily)
        {
            if (_questService == null || _profile == null)
            {
                return;
            }

            _questService.RecordPour(_profile.Progress.MaxLevel, daily ? 0 : DailyQuestRules.SealsIn(pour));
        }

        /// <summary>Registra avance de un encargo diario desde el flujo de juego (sin coste si el servicio no existe).</summary>
        internal void RecordQuestProgress(DailyQuestKind kind, int amount = 1)
        {
            if (_questService == null || _profile == null)
            {
                return;
            }

            _questService.Record(_profile.Progress.MaxLevel, kind, amount);
        }
    }
}
