#nullable enable
using System;
using AF.Economy;
using AF.Platform;
using AF.Save;

namespace AF.LiveOps
{
    /// <summary>Foto de los 3 Encargos diarios de TiTino para la UI (T9).</summary>
    public sealed class DailyQuestSnapshot
    {
        public DailyQuestSnapshot(string dateLocal, DailyQuestDef[] quests, int[] progress, int claimedMask, bool bonusClaimed, StockDelta bonusReward)
        {
            DateLocal = dateLocal;
            Quests = quests;
            Progress = progress;
            ClaimedMask = claimedMask;
            BonusClaimed = bonusClaimed;
            BonusReward = bonusReward;
        }

        public string DateLocal { get; }
        public DailyQuestDef[] Quests { get; }
        public int[] Progress { get; }
        public int ClaimedMask { get; }
        public bool BonusClaimed { get; }
        public StockDelta BonusReward { get; }

        public bool IsClaimed(int index) => (ClaimedMask & (1 << index)) != 0;
        public bool IsComplete(int index) => Progress[index] >= Quests[index].Target;
        public bool CanClaimQuest(int index) => IsComplete(index) && !IsClaimed(index);
        public bool CanClaimBonus => !BonusClaimed && ClaimedMask == DailyQuestRules.AllClaimedMask;

        public int ReadyCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Quests.Length; i++)
                {
                    if (CanClaimQuest(i))
                    {
                        n++;
                    }
                }

                return n + (CanClaimBonus ? 1 : 0);
            }
        }
    }

    /// <summary>
    /// Servicio de «Encargos de TiTino» (T9): conecta <see cref="DailyQuestRules"/> con el perfil (<see cref="Profile"/>),
    /// la cartera (<see cref="Wallet"/>) y el reloj local (<see cref="IClock"/>). Sin motor ni servidor.
    /// <para>
    /// El avance (<see cref="Record"/>, <see cref="RecordPour"/>, <see cref="RecordCampaignWin"/>) no reserva memoria y solo escribe
    /// el bloque <c>daily_quests</c> del perfil en memoria. <see cref="RecordPour"/> nunca guarda: lo llama la vista en mitad de un
    /// vertido, antes del guardado del nivel que lo sigue (<c>PersistState</c> o, si el vertido gana, el <c>level_state</c> borrado
    /// en el lote de la victoria; 02 R8), que guarda el perfil entero con <c>daily_quests</c>. <see cref="Record"/> y
    /// <see cref="RecordCampaignWin"/> guardan cuando un encargo se completa. Los cobros guardan con la cartera. Todo guardado
    /// propio es tolerante (<see cref="ProfileStoreExtensions.TrySave"/>): si falla, el cambio sigue en memoria y sale con el
    /// siguiente guardado del perfil, como en <see cref="Wallet"/>.
    /// </para>
    /// </summary>
    public sealed class DailyQuestService
    {
        private readonly Profile _profile;
        private readonly IProfileStore _store;
        private readonly Wallet _wallet;
        private readonly IClock _clock;
        private readonly DailyQuestRecord _rec = new DailyQuestRecord();

        public DailyQuestService(Profile profile, IProfileStore store, Wallet wallet, IClock clock)
        {
            _profile = profile ?? throw new ArgumentNullException(nameof(profile));
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        /// <summary>Guardados propios del servicio (un encargo completado o un cobro; diagnóstico y tests).</summary>
        public int Saves { get; private set; }

        /// <summary>El último guardado propio falló: el cambio sigue en memoria y sale con el siguiente guardado del perfil.</summary>
        public bool PendingSave { get; private set; }

        public DailyQuestSnapshot Peek(int maxLevel)
        {
            string today = _clock.LocalDateKey();
            Load();
            DailyQuestRules.Roll(_rec, today, maxLevel); // solo para mostrar: no se escribe
            string day = _rec.DateLocal!;
            DailyQuestDef[] defs = DailyQuestRules.Generate(day, _rec.StartLevel);
            var prog = new int[DailyQuestRecord.QuestCount];
            Array.Copy(_rec.Progress, prog, DailyQuestRecord.QuestCount);
            return new DailyQuestSnapshot(day, defs, prog, _rec.ClaimedMask, _rec.BonusClaimed, DailyQuestRules.BonusBagReward(day));
        }

        /// <summary>Avanza los encargos de <paramref name="kind"/>. Devuelve si cambió algún progreso.</summary>
        public bool Record(int maxLevel, DailyQuestKind kind, int amount = 1)
        {
            return Record(maxLevel, kind, amount, saveOnComplete: true);
        }

        private bool Record(int maxLevel, DailyQuestKind kind, int amount, bool saveOnComplete)
        {
            string today = _clock.LocalDateKey();
            Load();
            bool rolled = DailyQuestRules.Roll(_rec, today, maxLevel);
            bool changed = DailyQuestRules.Record(_rec, today, maxLevel, kind, amount, out bool completed);
            if (rolled || changed)
            {
                Store();
            }

            if (completed && saveOnComplete)
            {
                Save();
            }

            return changed;
        }

        /// <summary>
        /// Un vertido de la campaña con <paramref name="seals"/> cuias selladas: <c>MakePours</c> y <c>SealCuias</c>. No guarda,
        /// ni al completar un encargo: el guardado del nivel que sigue al vertido lleva el perfil entero (02 R8), y una escritura
        /// síncrona aquí, fuera del lote, podría esperar al escritor o lanzar en mitad del vertido.
        /// </summary>
        public bool RecordPour(int maxLevel, int seals)
        {
            bool changed = Record(maxLevel, DailyQuestKind.MakePours, 1, saveOnComplete: false);
            if (seals > 0)
            {
                changed |= Record(maxLevel, DailyQuestKind.SealCuias, seals, saveOnComplete: false);
            }

            return changed;
        }

        /// <summary>Una victoria de campaña: <c>WinLevels</c> y, si fue sin comodines, <c>CleanWin</c>.</summary>
        public bool RecordCampaignWin(int maxLevel, bool clean)
        {
            bool changed = Record(maxLevel, DailyQuestKind.WinLevels, 1);
            if (clean)
            {
                changed |= Record(maxLevel, DailyQuestKind.CleanWin, 1);
            }

            return changed;
        }

        public int TryClaimQuest(int maxLevel, int index)
        {
            string today = _clock.LocalDateKey();
            Load();
            int seeds = DailyQuestRules.TryClaimQuest(_rec, today, maxLevel, index);
            if (seeds <= 0)
            {
                return 0;
            }

            Store();
            _wallet.Apply(Transaction.Earn(SeedSource.Quest, seeds)); // guarda el perfil entero, con el encargo cobrado
            Save();
            return seeds;
        }

        public StockDelta TryClaimBonus()
        {
            string today = _clock.LocalDateKey();
            Load();
            StockDelta bag = DailyQuestRules.TryClaimBonus(_rec, today);
            if (bag.IsZero)
            {
                return StockDelta.None;
            }

            Store();
            for (int k = 0; k < BoosterKinds.Count; k++)
            {
                int units = bag.Get((BoosterKind)k);
                if (units > 0)
                {
                    _wallet.Apply(Transaction.GrantStock((BoosterKind)k, units));
                }
            }

            Save();
            return bag;
        }

        // Guardado tolerante, como Wallet.TrySave: IOException, UnauthorizedAccessException e InvalidOperationException dejan el
        // cambio en memoria (PendingSave) para el siguiente guardado del perfil.
        private void Save()
        {
            Saves++;
            PendingSave = !_store.TrySave(_profile);
        }

        // Copia daily_quests del perfil en el registro reutilizado, sin reservar memoria.
        private void Load()
        {
            DailyQuestsData? data = _profile.DailyQuests;
            if (data == null)
            {
                _rec.DateLocal = null;
                for (int i = 0; i < DailyQuestRecord.QuestCount; i++)
                {
                    _rec.Progress[i] = 0;
                }

                _rec.ClaimedMask = 0;
                _rec.BonusClaimed = false;
                _rec.StartLevel = DailyQuestRecord.NoStartLevel;
                return;
            }

            _rec.DateLocal = data.DateLocal;
            for (int i = 0; i < DailyQuestRecord.QuestCount; i++)
            {
                _rec.Progress[i] = i < data.Progress.Count ? Math.Max(0, data.Progress[i]) : 0;
            }

            _rec.ClaimedMask = data.ClaimedMask & DailyQuestRules.AllClaimedMask;
            _rec.BonusClaimed = data.BonusClaimed;
            _rec.StartLevel = data.StartLevel < 0 ? DailyQuestRecord.NoStartLevel : data.StartLevel;
        }

        // Escribe el registro en daily_quests, en su sitio (la lista solo se rehace si no tiene el largo).
        private void Store()
        {
            DailyQuestsData data = _profile.DailyQuests ??= new DailyQuestsData();
            data.DateLocal = _rec.DateLocal;
            if (data.Progress.Count != DailyQuestRecord.QuestCount)
            {
                data.Progress.Clear();
                for (int i = 0; i < DailyQuestRecord.QuestCount; i++)
                {
                    data.Progress.Add(0);
                }
            }

            for (int i = 0; i < DailyQuestRecord.QuestCount; i++)
            {
                data.Progress[i] = _rec.Progress[i];
            }

            data.ClaimedMask = _rec.ClaimedMask;
            data.BonusClaimed = _rec.BonusClaimed;
            data.StartLevel = _rec.StartLevel;
        }
    }
}
