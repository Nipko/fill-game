#nullable enable
using System;
using AF.LiveOps;
using NUnit.Framework;

namespace AF.LiveOps.Tests
{
    public sealed class DailyShareFormatterTests
    {
        [Test]
        public void WavesForBand_ReturnsOneToThreeWaves()
        {
            Assert.That(DailyShareFormatter.WavesForBand(1), Is.EqualTo("\U0001F30A"));
            Assert.That(DailyShareFormatter.WavesForBand(2), Is.EqualTo("\U0001F30A\U0001F30A"));
            Assert.That(DailyShareFormatter.WavesForBand(3), Is.EqualTo("\U0001F30A\U0001F30A\U0001F30A"));
        }

        [Test]
        public void PaletteLine_DeduplicatesAndMapsTintsDeterministically()
        {
            string line = DailyShareFormatter.PaletteLine(new[] { 1, 2, 3, 2, 0, -1, 4, 5 });
            string expected = DailyShareFormatter.ColorSquareForTint(1)
                + DailyShareFormatter.ColorSquareForTint(2)
                + DailyShareFormatter.ColorSquareForTint(3)
                + DailyShareFormatter.ColorSquareForTint(4)
                + DailyShareFormatter.ColorSquareForTint(5);
            Assert.That(line, Is.EqualTo(expected));
        }

        [Test]
        public void Format_BuildsFourLineWordleStyleMessageWithShortUrl()
        {
            string text = DailyShareFormatter.Format(
                "Tintalú · Reto del río · 7 nov \U0001F30A\U0001F30A",
                new[] { 1, 2, 3 },
                "✅ 14 vertidos · sin ayudas · racha 5",
                "example.org/r");
            string[] lines = text.Split('\n');
            Assert.That(lines.Length, Is.EqualTo(4));
            Assert.That(lines[0], Is.EqualTo("Tintalú · Reto del río · 7 nov \U0001F30A\U0001F30A"));
            Assert.That(lines[1], Is.EqualTo(DailyShareFormatter.PaletteLine(new[] { 1, 2, 3 })));
            Assert.That(lines[2], Is.EqualTo("✅ 14 vertidos · sin ayudas · racha 5"));
            Assert.That(lines[3], Is.EqualTo("example.org/r"), "el enlace lo da Remote Config (ui_share_daily_url), no el código");
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void Format_WithoutUrl_DropsTheLinkLine(string? url)
        {
            string text = DailyShareFormatter.Format("h", new[] { 1 }, "s", url);
            Assert.That(text, Is.EqualTo("h\n" + DailyShareFormatter.PaletteLine(new[] { 1 }) + "\ns"));
        }

        [Test]
        public void Formatter_DoesNotWriteTheBrandInCode()
        {
            // Regla 6 de CLAUDE.md: el dominio de la marca llega por Remote Config; sin enlace, el texto no lleva ninguno.
            string text = DailyShareFormatter.Format("h", null, "s", null);
            Assert.That(text.Contains("tintalu"), Is.False);
            Assert.That(text.Contains("/r"), Is.False);
        }

        [Test]
        public void Format_ThrowsOnNullArguments()
        {
            Assert.Throws<ArgumentNullException>(() => DailyShareFormatter.Format(null!, new[] { 1 }, "ok", "u"));
            Assert.Throws<ArgumentNullException>(() => DailyShareFormatter.Format("h", new[] { 1 }, null!, "u"));
        }
    }
}
