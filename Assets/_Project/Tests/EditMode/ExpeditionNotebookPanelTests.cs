#nullable enable
using System;
using AF.Economy;
using AF.Localization;
using AF.Platform;
using AF.Presentation;
using AF.Save;
using AF.UI;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AF.Tests.EditMode
{
    /// <summary>
    /// Cuaderno de Expedición (T11 [P]): la cabecera es su propio título (<c>expedition_title</c>) y la fila de la fauna lleva su
    /// rótulo (<c>expedition_fauna</c>), no los de otra pantalla; las demás filas, los de sus colecciones.
    /// </summary>
    public sealed class ExpeditionNotebookPanelTests
    {
        private ProceduralArt _art = null!;
        private GameObject _host = null!;
        private LocStateSnapshot _loc;

        [SetUp]
        public void SetUp()
        {
            _loc = LocStateSnapshot.Take();
            LocSetUpFixture.ConfigureEs419();
            _art = new ProceduralArt("white");
            _host = new GameObject("ExpeditionNotebookHost", typeof(RectTransform));
        }

        [TearDown]
        public void TearDown()
        {
            _loc.Restore();
            Object.DestroyImmediate(_host);
            _art.Dispose();
        }

        [Test]
        public void Show_PutsTheNotebookTitle_AndTheWildlifeLabel()
        {
            Profile profile = Wallet.NewProfile(new ManualClock(new DateTime(2026, 11, 29, 17, 0, 0, DateTimeKind.Utc)));
            var panel = new ExpeditionNotebookPanel(_host.transform, _art, profile, () => { });
            Assert.That(panel.Visible, Is.False);
            panel.Show();
            Assert.That(panel.Visible, Is.True);
            Assert.That(panel.TitleText, Is.EqualTo("Cuaderno de Expedición"));
            Assert.That(panel.RowTitle(0), Is.EqualTo("Frutas del río"));
            Assert.That(panel.RowTitle(1), Is.EqualTo("Fauna avistada"));
            Assert.That(panel.RowTitle(2), Is.EqualTo("Artesanías"));
            Assert.That(panel.RowTitle(3), Is.EqualTo("Marcos de país"));
            Assert.That(panel.TitleText, Is.EqualTo(Loc.T(PhaseCText.Keys.ExpeditionTitle)));
            Assert.That(panel.RowTitle(1), Is.EqualTo(Loc.T(PhaseCText.Keys.ExpeditionFauna)));
            panel.Hide();
            Assert.That(panel.Visible, Is.False);
        }
    }
}
