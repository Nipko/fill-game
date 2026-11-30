#nullable enable
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using AF.Boosters;
using AF.Core.Rules;
using AF.Core.Session;
using AF.Economy;
using AF.GameFlow;
using AF.Levels;
using AF.LiveOps;
using AF.Save;
using AF.Solver.Search;
using NUnit.Framework;

namespace AF.Tests.EditMode
{
    /// <summary>
    /// La victoria sin comodines de los Encargos de TiTino (T9 [P]) en el aviso de nivel terminado (<see cref="LevelFlow.LevelPlayed"/>):
    /// limpia sin comodines; la rompen la Marea, la Morpho cobrada, la Luciérnaga, la Pororoca y una cuia añadida, salvo la Cuia
    /// extra que regala Capi en el nivel 8; reintentar vuelve a empezar limpio. Y el avance de un vertido en el guardado del nivel:
    /// <see cref="DailyQuestService.RecordPour"/> no escribe y el guardado que sigue al vertido (o el de la victoria) lo lleva.
    /// </summary>
    public sealed class CleanWinHookTests
    {
        [Test]
        public void AWinWithoutBoosters_IsClean()
        {
            var rig = new StreakFlowRig(offset: 22);
            var seen = new List<LevelPlayedInfo>();
            rig.Flow.LevelPlayed += seen.Add;
            rig.Start(25);
            Assert.That(rig.Flow.AttemptIsClean, Is.True);
            LevelStateTests.Win(rig.Flow);
            Assert.That(seen.Count, Is.EqualTo(1));
            Assert.That(seen[0].Won, Is.True);
            Assert.That(seen[0].Clean, Is.True);
        }

        [Test]
        public void AWinWithATide_IsNotClean()
        {
            var rig = new StreakFlowRig(offset: 22);
            rig.Economy.Wallet.Apply(Transaction.GrantStock(BoosterKind.Undo, 3));
            var seen = new List<LevelPlayedInfo>();
            rig.Flow.LevelPlayed += seen.Add;
            rig.Start(25);

            Pour first = LevelStateTests.Solve(rig.Flow).GetMove(0);
            Assert.That(rig.Flow.TapCuia(first.Source).Kind, Is.EqualTo(TapKind.Selected));
            Assert.That(rig.Flow.TapCuia(first.Target).Kind, Is.EqualTo(TapKind.Poured));
            Assert.That(rig.Flow.PressUndo(), Is.True);
            Assert.That(rig.Flow.AttemptIsClean, Is.False);

            LevelStateTests.Win(rig.Flow);
            Assert.That(seen.Count, Is.EqualTo(1));
            Assert.That(seen[0].Won, Is.True);
            Assert.That(seen[0].Clean, Is.False);
        }

        [Test]
        public void AChargedMorpho_IsNotClean()
        {
            var rig = new LevelStateTests.Rig(seeds: 500, packs: TestPacks.Campaign);
            var seen = new List<LevelPlayedInfo>();
            rig.Flow.LevelPlayed += seen.Add;
            rig.Start(15); // Morpho desde el 12
            Assert.That(rig.Flow.PressHint(), Is.True);
            Assert.That(rig.Flow.AttemptIsClean, Is.True, "pedirla no cobra");
            var watch = Stopwatch.StartNew();
            while (rig.Flow.HintThinking)
            {
                Assert.That(watch.ElapsedMilliseconds, Is.LessThan(20000), "Morpho no respondió");
                Thread.Sleep(1);
                rig.Flow.Tick(16, true);
            }

            Assert.That(rig.Economy.Wallet.Seeds, Is.LessThan(500), "cobrada al dar el vertido");
            Assert.That(rig.Flow.AttemptIsClean, Is.False);
            LevelStateTests.Win(rig.Flow);
            Assert.That(seen.Count, Is.EqualTo(1));
            Assert.That(seen[0].Clean, Is.False);
        }

        [Test]
        public void ARevealWithTheFirefly_IsNotClean()
        {
            var rig = new LevelStateTests.Rig(seeds: 500, packs: TestPacks.Campaign);
            var seen = new List<LevelPlayedInfo>();
            rig.Flow.LevelPlayed += seen.Add;
            rig.Start(100); // estreno de Aguas turbias: la cuia 0 tiene ocultas
            Assert.That(rig.Flow.BeginRevealSelection(RevealPayment.Seeds), Is.True);
            Assert.That(rig.Flow.AttemptIsClean, Is.True, "abrir la selección no cobra");
            rig.Flow.TapCuia(0);
            Assert.That(rig.Economy.Wallet.Seeds, Is.LessThan(500), "cobrada");
            Assert.That(rig.Flow.AttemptIsClean, Is.False);
            LevelStateTests.Win(rig.Flow);
            Assert.That(seen.Count, Is.EqualTo(1));
            Assert.That(seen[0].Clean, Is.False);
        }

        [Test]
        public void AShuffleWithThePororoca_IsNotClean()
        {
            var economy = new EconomyFixture(1000);
            var flow = new LevelFlow(
                LevelCatalog.Create(TestPacks.Campaign), new MemoryProgressStore(30, 29), new RecordingListener(), GameConfig.TapSwitchSelection,
                PourModes.Default, economy.Wallet);
            var seen = new List<LevelPlayedInfo>();
            flow.LevelPlayed += seen.Add;
            flow.Load(30); // Pororoca desde el 30
            flow.TapAnywhere();
            flow.Tick(flow.IntroDurationMs, true);
            Assert.That(flow.Phase, Is.EqualTo(FlowPhase.Playing));
            var buffer = new Pour[PourRules.MaxPours];
            Assert.That(PourRules.CollectUsefulMoves(flow.Session.Current, true, buffer), Is.GreaterThan(0));
            Assert.That(flow.TapCuia(buffer[0].Source).Kind, Is.EqualTo(TapKind.Selected));
            Assert.That(flow.TapCuia(buffer[0].Target).Kind, Is.EqualTo(TapKind.Poured));
            flow.Tick(16, true);
            Assert.That(flow.AttemptIsClean, Is.True);
            Assert.That(flow.UseShuffle()!.Value.Succeeded, Is.True);
            Assert.That(flow.AttemptIsClean, Is.False);
            LevelStateTests.Win(flow);
            Assert.That(seen.Count, Is.EqualTo(1));
            Assert.That(seen[0].Clean, Is.False);
        }

        [Test]
        public void AnAddedCuia_IsNotClean()
        {
            var rig = new StreakFlowRig(offset: 22, seeds: 500);
            var seen = new List<LevelPlayedInfo>();
            rig.Flow.LevelPlayed += seen.Add;
            rig.Start(25);
            Assert.That(rig.Flow.UseExtraCuia()!.IsApplied, Is.True, "pagada con semillas");
            Assert.That(rig.Flow.Attempt.Added.Count, Is.EqualTo(1));
            Assert.That(rig.Flow.AttemptIsClean, Is.False);
            LevelStateTests.Win(rig.Flow);
            Assert.That(seen.Count, Is.EqualTo(1));
            Assert.That(seen[0].Clean, Is.False);
        }

        [Test]
        public void CapisGiftedExtraCuiaOnLevel8_StaysClean()
        {
            // Decisión del integrador (la recomendada): un regalo del tutorial no rompe la victoria limpia.
            var rig = new StreakFlowRig(offset: 0, maxLevel: 7);
            var seen = new List<LevelPlayedInfo>();
            rig.Flow.LevelPlayed += seen.Add;
            rig.Start(8);
            Assert.That(rig.Listener.Saw("gift:1"), Is.True, "Capi regala la Cuia extra del 8");
            Assert.That(rig.Flow.UseExtraCuia()!.IsApplied, Is.True);
            Assert.That(rig.Economy.Wallet.Stock.Get(BoosterKind.ExtraCuia), Is.EqualTo(0), "pagada con la regalada");
            Assert.That(rig.Flow.Attempt.GiftedExtraCuias, Is.EqualTo(1));
            Assert.That(rig.Flow.AttemptIsClean, Is.True);
            LevelStateTests.Win(rig.Flow);
            Assert.That(seen.Count, Is.EqualTo(1));
            Assert.That(seen[0].Clean, Is.True);
        }

        [Test]
        public void AnExtraCuiaThatIsNotCapisGift_IsNotClean()
        {
            // Con una Cuia extra ya en el stock Capi no regala nada: la que se gasta es un comodín.
            var rig = new StreakFlowRig(offset: 0, maxLevel: 7);
            rig.Economy.Profile.Stock.ExtraCuia = 1;
            rig.Start(8);
            Assert.That(rig.Listener.Saw("gift:1"), Is.False);
            Assert.That(rig.Flow.UseExtraCuia()!.IsApplied, Is.True);
            Assert.That(rig.Flow.Attempt.GiftedExtraCuias, Is.EqualTo(0));
            Assert.That(rig.Flow.AttemptIsClean, Is.False);

            // Con el regalo ya gastado, la que se compra con semillas al salir y volver a entrar en el 8 tampoco.
            var gifted = new StreakFlowRig(offset: 0, maxLevel: 7, seeds: 500);
            gifted.Start(8);
            Assert.That(gifted.Flow.UseExtraCuia()!.IsApplied, Is.True);
            gifted.Flow.LeaveLevel();
            gifted.Start(8);
            Assert.That(gifted.Flow.AttemptIsClean, Is.True, "al volver a entrar, sin cuias añadidas");
            Assert.That(gifted.Flow.UseExtraCuia()!.IsApplied, Is.True, "ahora con semillas");
            Assert.That(gifted.Economy.Wallet.Seeds, Is.LessThan(500));
            Assert.That(gifted.Flow.AttemptIsClean, Is.False);
        }

        [Test]
        public void AfterARetry_TheAttemptIsCleanAgain()
        {
            var rig = new StreakFlowRig(offset: 22);
            rig.Economy.Wallet.Apply(Transaction.GrantStock(BoosterKind.Undo, 3));
            var seen = new List<LevelPlayedInfo>();
            rig.Flow.LevelPlayed += seen.Add;
            rig.Start(25);
            Pour first = LevelStateTests.Solve(rig.Flow).GetMove(0);
            Assert.That(rig.Flow.TapCuia(first.Source).Kind, Is.EqualTo(TapKind.Selected));
            Assert.That(rig.Flow.TapCuia(first.Target).Kind, Is.EqualTo(TapKind.Poured));
            Assert.That(rig.Flow.PressUndo(), Is.True);
            Assert.That(rig.Flow.AttemptIsClean, Is.False);

            Assert.That(rig.Flow.PressRestart(), Is.True, "Volver a la orilla sin vertidos: gratis");
            rig.Flow.TapAnywhere(); // salta la intro corta
            Assert.That(rig.Flow.Phase, Is.EqualTo(FlowPhase.Playing));
            Assert.That(rig.Flow.AttemptIsClean, Is.True, "el intento nuevo empieza limpio");
            LevelStateTests.Win(rig.Flow);
            Assert.That(seen.Count, Is.EqualTo(1));
            Assert.That(seen[0].Clean, Is.True);
        }

        [Test]
        public void QuestPourProgress_GoesOutWithTheLevelSave_AlsoOnTheWinningPour()
        {
            // B1: el avance de los Encargos de un vertido no se guarda en mitad del vertido; lo lleva el guardado del nivel que lo
            // sigue (PersistState, o el level_state borrado en la escritura de la victoria), que guarda el perfil entero.
            var rig = new StreakFlowRig(offset: 22);
            Profile profile = rig.Economy.Profile;
            MemoryProfileStore store = rig.Economy.Store;
            rig.Flow.StateStore = new ProfileLevelStateStore(profile, store);
            var quests = new DailyQuestService(profile, store, rig.Economy.Wallet, rig.Economy.Clock);
            int max = profile.Progress.MaxLevel;
            int target = quests.Peek(max).Quests[0].Target; // MakePours o SealCuias: RecordPour(max, 1) avanza los dos
            rig.Start(25);
            SolveResult solution = LevelStateTests.Solve(rig.Flow);
            Assert.That(solution.MoveCount, Is.GreaterThan(1));

            // Un vertido a mitad del nivel.
            Pour first = solution.GetMove(0);
            Assert.That(rig.Flow.TapCuia(first.Source).Kind, Is.EqualTo(TapKind.Selected));
            int saves = store.SaveCount;
            quests.RecordPour(max, 1); // lo que hace la vista en OnTap, antes de PersistState
            Assert.That(store.SaveCount, Is.EqualTo(saves), "RecordPour no escribe");
            Assert.That(rig.Flow.TapCuia(first.Target).Kind, Is.EqualTo(TapKind.Poured));
            Assert.That(store.SaveCount, Is.EqualTo(saves + 1), "el guardado del vertido");
            Assert.That(ProfileJson.Deserialize(store.Json!).DailyQuests!.Progress[0], Is.EqualTo(1), "lleva el avance");

            // El vertido que gana completa el encargo: lo lleva la escritura de la victoria.
            profile.DailyQuests!.Progress[0] = target - 1;
            for (int i = 1; i < solution.MoveCount; i++)
            {
                Pour move = solution.GetMove(i);
                rig.Flow.TapCuia(move.Source);
                if (i == solution.MoveCount - 1)
                {
                    saves = store.SaveCount;
                    quests.RecordPour(max, 1);
                    Assert.That(store.SaveCount, Is.EqualTo(saves), "ni al completar el encargo");
                    Assert.That(quests.Saves, Is.EqualTo(0));
                }

                rig.Flow.TapCuia(move.Target);
            }

            Assert.That(rig.Flow.Session.Status, Is.EqualTo(LevelStatus.Won));
            Profile saved = ProfileJson.Deserialize(store.Json!);
            Assert.That(saved.LevelState, Is.Null, "el nivel resuelto");
            Assert.That(saved.DailyQuests!.Progress[0], Is.EqualTo(target), "y el encargo completado por el vertido ganador");
        }

        [Test]
        public void AFail_IsNeverClean()
        {
            Assert.That(new LevelPlayedInfo(10, false, false, true).Clean, Is.False);
            Assert.That(new LevelPlayedInfo(10, true, false).Clean, Is.False, "el aviso de 3 datos no dice nada de los comodines");
        }
    }
}
