#nullable enable
using System;
using AF.Economy;
using AF.LiveOps;
using AF.Localization;
using AF.Presentation;
using AF.Save;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AF.UI
{
    /// <summary>
    /// Cuaderno de Expedición unificado (T11): muestra en un solo panel el progreso de colección del jugador
    /// (Frutas del río, Fauna avistada, Artesanías y Marcos de país) con barras de avance <c>k/N</c>.
    /// </summary>
    public sealed class ExpeditionNotebookPanel
    {
        public const int SortingOrder = 35;
        private const float MaxPanelW = 328f;
        private const float RowH = 54f;
        private const float Gap = 8f;
        private const int SectionCount = 4;

        private readonly OverlayCanvas _canvas;
        private readonly ProceduralArt _art;
        private readonly Profile _profile;
        private readonly RectTransform _panel;
        private readonly Image _surface;
        private readonly TextMeshProUGUI _title;
        private readonly Image _titlePlate;
        private readonly Image[] _rowPlates = new Image[SectionCount];
        private readonly TextMeshProUGUI[] _rowTitles = new TextMeshProUGUI[SectionCount];
        private readonly TextMeshProUGUI[] _rowCounts = new TextMeshProUGUI[SectionCount];
        private readonly Image[] _barTracks = new Image[SectionCount];
        private readonly Image[] _barFills = new Image[SectionCount];
        private readonly float[] _ratios = new float[SectionCount];
        private readonly ReliefParts _closeButton;

        public ExpeditionNotebookPanel(Transform host, ProceduralArt art, Profile profile, Action onClose)
        {
            _art = art ?? throw new ArgumentNullException(nameof(art));
            _profile = profile ?? throw new ArgumentNullException(nameof(profile));
            if (onClose == null)
            {
                throw new ArgumentNullException(nameof(onClose));
            }

            _canvas = new OverlayCanvas("ExpeditionNotebookCanvas", host, SortingOrder);
            ModalKit.Dim("Dim", _canvas.Root, 0.55f);
            _panel = ModalKit.Card("NotebookPanel", _canvas.Root, art, out _surface);
            _title = ModalKit.Header(_panel, art, PhaseCText.ExpeditionTitle, out _titlePlate);

            for (int i = 0; i < SectionCount; i++)
            {
                _rowPlates[i] = UiBuilder.Image("Sec" + i, _panel, art.RoundedRect, new Color(Palette.UiPaper.r, Palette.UiPaper.g, Palette.UiPaper.b, 0.94f));
                _rowTitles[i] = UiBuilder.Label("Title" + i, _rowPlates[i].transform, TextStyle.PlainBold, string.Empty, 14f, Palette.UiInk, TextAlignmentOptions.MidlineLeft);
                _rowCounts[i] = UiBuilder.Label("Count" + i, _rowPlates[i].transform, TextStyle.PlainBold, string.Empty, 14f, Palette.UiWood, TextAlignmentOptions.MidlineRight);
                _barTracks[i] = UiBuilder.Image("Track" + i, _rowPlates[i].transform, art.RoundedRect, new Color(Palette.FamilyWood.Light.r, Palette.FamilyWood.Light.g, Palette.FamilyWood.Light.b, 0.35f));
                _barFills[i] = UiBuilder.Image("Fill" + i, _barTracks[i].transform, art.RoundedRect, Palette.FamilyLeaf.Base);
            }

            _closeButton = ModalKit.Cta("Close", _panel, art.CtaLeafLarge, TextStyle.CtaLeaf, LogbookText.Plain(LogbookText.Keys.Close), 20f, onClose, out _);
            _canvas.Canvas.gameObject.SetActive(false);
        }

        public bool Visible => _canvas.Canvas.gameObject.activeSelf;

        public Button CloseButton => _closeButton.Button;

        /// <summary>Cabecera (tests).</summary>
        public string TitleText => _title.text;

        /// <summary>Rótulo de la fila <paramref name="index"/> (0 frutas, 1 fauna, 2 artesanías, 3 marcos de país; tests).</summary>
        public string RowTitle(int index) => _rowTitles[index].text;

        public void Show()
        {
            _canvas.Measure();
            Refresh();
            _canvas.Canvas.gameObject.SetActive(true);
        }

        public void Hide()
        {
            _canvas.Canvas.gameObject.SetActive(false);
        }

        private void Refresh()
        {
            _title.text = PhaseCText.ExpeditionTitle;
            SetSection(0, Loc.T("fact_sheet_title"), _profile.Album.Fruits.Count, 14);
            SetSection(1, PhaseCText.ExpeditionFauna, _profile.Fauna.Sighted.Count, 14);
            // Solo cuenta lo que hay en cada catálogo: los marcos de Artesanías que salieron (2026-11-29) no suman.
            SetSection(2, PhaseCText.CraftTitle, CraftCatalog.CountOwned(_profile.Entitlements.Crafts), CraftCatalog.All.Count);
            SetSection(3, Loc.T("avatar_frames_title"), AvatarFrames.Owned(_profile.Entitlements.Frames).Count, AvatarFrames.Count);
            Layout();
        }

        private void SetSection(int index, string label, int collected, int total)
        {
            var prog = new ExpeditionWorldProgress(index + 1, collected, total, string.Empty);
            _rowTitles[index].text = label;
            _rowCounts[index].text = PhaseCText.QuestProgress(prog.Collected, prog.Total);
            _ratios[index] = prog.Ratio;
        }

        private void Layout()
        {
            float w = Mathf.Min(MaxPanelW, _canvas.Width - 32f);
            float inner = w - 32f;
            UiBuilder.Place(_titlePlate.rectTransform, 20f, 12f, w - 40f, 44f);
            float y = 68f;
            for (int i = 0; i < SectionCount; i++)
            {
                UiBuilder.Place(_rowPlates[i].rectTransform, 16f, y, inner, RowH);
                UiBuilder.Place(_rowTitles[i].rectTransform, 12f, 6f, inner - 92f, 22f);
                UiBuilder.Place(_rowCounts[i].rectTransform, inner - 76f, 6f, 64f, 22f);
                float trackW = inner - 24f;
                UiBuilder.Place(_barTracks[i].rectTransform, 12f, 34f, trackW, 10f);
                float fillW = Mathf.Max(0f, trackW * _ratios[i]);
                _barFills[i].gameObject.SetActive(fillW > 1f);
                UiBuilder.Place(_barFills[i].rectTransform, 0f, 0f, fillW, 10f);
                y += RowH + Gap;
            }

            y += 6f;
            ModalKit.Place(_closeButton, 36f, y, w - 72f);
            y += ModalKit.HeightOf(_closeButton) + 22f;
            float x = (_canvas.Width - w) * 0.5f;
            float top = Mathf.Max(48f, (_canvas.Height - y) * 0.5f);
            ModalKit.Size(_panel, _surface, _art, x, top, w, y);
        }
    }
}
