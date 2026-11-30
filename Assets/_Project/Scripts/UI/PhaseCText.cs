#nullable enable
using AF.LiveOps;
using AF.Localization;

namespace AF.UI
{
    /// <summary>Textos localizados de Fase C: Encargos de TiTino (T9), Flotillas (T10) y Artesanías (T11).</summary>
    public static class PhaseCText
    {
        public static class Keys
        {
            public const string CraftButton = "craft_button";
            public const string CraftTitle = "craft_title";
            public const string CraftCanoeFirefly = "craft_canoe_firefly_lantern";
            public const string CraftCanoeBasket = "craft_canoe_fruit_basket";
            public const string CraftCanoeCanopy = "craft_canoe_palm_canopy";
            public const string CraftLidVitoria = "craft_lid_vitoria_regia";
            public const string CraftLidMarajoara = "craft_lid_marajoara";
            public const string CraftLidCarved = "craft_lid_carved_wood";
            public const string CraftFrameGold = "craft_frame_gold_river";
            public const string CraftFrameEmerald = "craft_frame_emerald_canopy";
            public const string ExpeditionButton = "expedition_button";
            public const string ExpeditionTitle = "expedition_title";
            public const string ExpeditionFauna = "expedition_fauna";

            public const string LeagueFlotillaPodium = "league_flotilla_podium";

            public const string QuestButton = "quest_button";
            public const string QuestTitle = "quest_title";
            public const string QuestBagReady = "quest_bag_ready";
            public const string QuestSealCuias = "quest_seal_cuias";
            public const string QuestWinLevels = "quest_win_levels";
            public const string QuestPlayDaily = "quest_play_daily";
            public const string QuestMakePours = "quest_make_pours";
            public const string QuestCleanWin = "quest_clean_win";
            public const string QuestProgress = "quest_progress";
        }

        public static readonly string[] AllKeys =
        {
            Keys.CraftButton, Keys.CraftTitle,
            Keys.CraftCanoeFirefly, Keys.CraftCanoeBasket, Keys.CraftCanoeCanopy,
            Keys.CraftLidVitoria, Keys.CraftLidMarajoara, Keys.CraftLidCarved,
            Keys.CraftFrameGold, Keys.CraftFrameEmerald, Keys.ExpeditionButton,
            Keys.ExpeditionTitle, Keys.ExpeditionFauna,
            Keys.LeagueFlotillaPodium,
            Keys.QuestButton, Keys.QuestTitle, Keys.QuestBagReady,
            Keys.QuestSealCuias, Keys.QuestWinLevels, Keys.QuestPlayDaily,
            Keys.QuestMakePours, Keys.QuestCleanWin, Keys.QuestProgress,
        };

        public static string CraftButton => Loc.T(Keys.CraftButton);
        public static string CraftTitle => Loc.T(Keys.CraftTitle);
        public static string ExpeditionButton => Loc.T(Keys.ExpeditionButton);

        /// <summary>Cabecera del Cuaderno de Expedición (T11).</summary>
        public static string ExpeditionTitle => Loc.T(Keys.ExpeditionTitle);

        /// <summary>Rótulo de la fila de la fauna avistada en el Cuaderno de Expedición (T11).</summary>
        public static string ExpeditionFauna => Loc.T(Keys.ExpeditionFauna);
        public static string QuestButton => Loc.T(Keys.QuestButton);
        public static string QuestTitle => Loc.T(Keys.QuestTitle);
        public static string QuestBagReady => Loc.T(Keys.QuestBagReady);

        public static string CraftName(string itemId)
        {
            switch (itemId)
            {
                case "canoe_firefly_lantern": return Loc.T(Keys.CraftCanoeFirefly);
                case "canoe_fruit_basket": return Loc.T(Keys.CraftCanoeBasket);
                case "canoe_palm_canopy": return Loc.T(Keys.CraftCanoeCanopy);
                case "lid_vitoria_regia": return Loc.T(Keys.CraftLidVitoria);
                case "lid_marajoara": return Loc.T(Keys.CraftLidMarajoara);
                case "lid_carved_wood": return Loc.T(Keys.CraftLidCarved);
                case "frame_gold_river": return Loc.T(Keys.CraftFrameGold);
                case "frame_emerald_canopy": return Loc.T(Keys.CraftFrameEmerald);
                default: return itemId;
            }
        }

        public static string QuestLabel(DailyQuestKind kind, int target)
        {
            switch (kind)
            {
                case DailyQuestKind.SealCuias: return Loc.T(Keys.QuestSealCuias, LocArgs.OfDigits("n", target));
                case DailyQuestKind.WinLevels: return Loc.T(Keys.QuestWinLevels, LocArgs.OfDigits("n", target));
                case DailyQuestKind.PlayDailyChallenge: return Loc.T(Keys.QuestPlayDaily);
                case DailyQuestKind.MakePours: return Loc.T(Keys.QuestMakePours, LocArgs.OfDigits("n", target));
                case DailyQuestKind.CleanWin: return Loc.T(Keys.QuestCleanWin);
                default: return QuestTitle;
            }
        }

        public static string QuestProgress(int done, int target)
        {
            return Loc.T(Keys.QuestProgress, LocArgs.OfDigits("done", done).AndDigits("target", target));
        }

        public static string FlotillaPodium(int rank, int seeds)
        {
            return Loc.T(Keys.LeagueFlotillaPodium, LocArgs.OfDigits("rank", rank).And("seeds", seeds));
        }
    }
}
