#nullable enable
using System;
using AF.Economy;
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
            if (_profile == null || _profileStore == null || _wallet == null || _art == null)
            {
                return;
            }

            IClock clock = _logbookClock ?? LaunchOptions.ClockOverride ?? SystemClock.Instance;
            _questService = new DailyQuestService(_profile, _profileStore, _wallet, clock);
            _questsPanel = new DailyQuestsPanel(transform, _art, _questService, CloseQuests);
            _craftService = new CraftService(_profile, _profileStore, _wallet);
            _craftsPanel = new CraftsPanel(transform, _art, _craftService, CloseCrafts);
            _craftsPanel.CraftChanged = SyncEquippedCrafts;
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
