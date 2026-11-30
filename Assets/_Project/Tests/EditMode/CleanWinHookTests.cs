#nullable enable
using System.Collections.Generic;
using AF.Core.Rules;
using AF.Economy;
using AF.GameFlow;
using NUnit.Framework;

namespace AF.Tests.EditMode
{
    /// <summary>
    /// La victoria sin comodines de los Encargos de TiTino (T9 [P]) en el aviso de nivel terminado (<see cref="LevelFlow.LevelPlayed"/>):
    /// limpia sin Marea ni otros comodines; con una Marea, no. Y el aviso en el servicio: una victoria de campaña avanza
    /// <c>WinLevels</c> y, limpia, <c>CleanWin</c>.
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
        public void AFail_IsNeverClean()
        {
            Assert.That(new LevelPlayedInfo(10, false, false, true).Clean, Is.False);
            Assert.That(new LevelPlayedInfo(10, true, false).Clean, Is.False, "el aviso de 3 datos no dice nada de los comodines");
        }
    }
}
