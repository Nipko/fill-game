#nullable enable
using System;
using AF.Economy;
using AF.Localization;
using AF.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AF.UI
{
    /// <summary>
    /// Panel modal de «Artesanías» (T11): sumidero cosmético por semillas (2.500–6.000 semillas, sin efecto jugable) para
    /// comprar y equipar adornos de la canoa de Capi, tapas de sellado y marcos de avatar.
    /// <para>Sin saldo, el precio sale en gris pero el toque responde (D-061 y observación 6 de la jornada 5; observación 5 de la
    /// prueba de la 1.2.0 del 2026-11-30): no cobra nada y late «Te faltan {n} semillas» bajo el saldo (con Reducir movimiento,
    /// solo se atenúa), como «Llenar canoas» en gris; TalkBack lee el precio con lo que falta (<see cref="GreyA11y"/>).</para>
    /// </summary>
    public sealed class CraftsPanel
    {
        public const int SortingOrder = 34;
        private const float MaxPanelW = 328f;
        private const float RowH = 52f;
        private const float Gap = 6f;

        private readonly OverlayCanvas _canvas;
        private readonly ProceduralArt _art;
        private readonly CraftService _service;
        private readonly RectTransform _panel;
        private readonly Image _surface;
        private readonly TextMeshProUGUI _title;
        private readonly Image _titlePlate;
        private readonly TextMeshProUGUI _balance;
        private readonly TextMeshProUGUI _missingNote;
        private readonly NotePulse _missingPulse;
        private readonly int[] _rowMissing;
        private readonly Image[] _rowPlates;
        private readonly TextMeshProUGUI[] _rowNames;
        private readonly ReliefParts[] _rowActions;
        private readonly TextMeshProUGUI[] _rowActionLabels;
        private readonly ReliefParts _closeButton;

        public CraftsPanel(Transform host, ProceduralArt art, CraftService service, Action onClose)
        {
            _art = art ?? throw new ArgumentNullException(nameof(art));
            _service = service ?? throw new ArgumentNullException(nameof(service));
            if (onClose == null)
            {
                throw new ArgumentNullException(nameof(onClose));
            }

            int count = CraftCatalog.All.Count;
            _rowPlates = new Image[count];
            _rowNames = new TextMeshProUGUI[count];
            _rowActions = new ReliefParts[count];
            _rowActionLabels = new TextMeshProUGUI[count];
            _rowMissing = new int[count];

            _canvas = new OverlayCanvas("CraftsCanvas", host, SortingOrder);
            ModalKit.Dim("Dim", _canvas.Root, 0.55f);
            _panel = ModalKit.Card("CraftsPanel", _canvas.Root, art, out _surface);
            _title = ModalKit.Header(_panel, art, PhaseCText.CraftTitle, out _titlePlate);
            _balance = ModalKit.Line("Balance", _panel, string.Empty, 15f, Palette.UiWood);
            _missingNote = ModalKit.Line("MissingNote", _panel, string.Empty, 13f, Palette.UiRedWarning);
            _missingNote.gameObject.SetActive(false);
            _missingPulse = new NotePulse(_missingNote);

            for (int i = 0; i < count; i++)
            {
                string itemId = CraftCatalog.All[i].Id;
                _rowPlates[i] = UiBuilder.Image("Craft" + i, _panel, art.RoundedRect, new Color(Palette.UiPaper.r, Palette.UiPaper.g, Palette.UiPaper.b, 0.94f));
                _rowNames[i] = UiBuilder.Label("Name" + i, _rowPlates[i].transform, TextStyle.PlainBold, PhaseCText.CraftName(itemId), 13f, Palette.UiInk, TextAlignmentOptions.MidlineLeft);
                int row = i;
                _rowActions[i] = ModalKit.Cta("Act" + i, _rowPlates[i].transform, art.CtaWood, TextStyle.CtaWater, string.Empty, 14f, () => OnRowPressed(row, itemId), out _rowActionLabels[i]);
                GreyA11y.Register(_rowActions[i].Button, () => _rowMissing[row]); // TalkBack: «2.500, Te faltan 500 semillas»
            }

            _closeButton = ModalKit.Cta("Close", _panel, art.CtaLeafLarge, TextStyle.CtaLeaf, LogbookText.Plain(LogbookText.Keys.Close), 20f, onClose, out _);
            _canvas.Canvas.gameObject.SetActive(false);
        }

        public bool Visible => _canvas.Canvas.gameObject.activeSelf;

        public Button CloseButton => _closeButton.Button;

        public Button RowActionButton(int index) => _rowActions[index].Button;

        /// <summary>Semillas que faltan para comprar la fila <paramref name="index"/> (0 con saldo, comprada o puesta).</summary>
        internal int RowMissingSeeds(int index) => _rowMissing[index];

        /// <summary>«Te faltan {n} semillas» bajo el saldo, tras tocar un precio en gris (tests).</summary>
        internal TextMeshProUGUI MissingNote => _missingNote;

        /// <summary>El latido de «Te faltan {n} semillas» (tests).</summary>
        internal NotePulse MissingPulse => _missingPulse;

        /// <summary>Reducir movimiento (02 §12): la respuesta en gris solo se atenúa. Sin poner, con movimiento.</summary>
        public Func<bool>? ReduceMotion { get; set; }

        /// <summary>Avanza el latido de «Te faltan {n} semillas». Sin asignaciones.</summary>
        public void Tick(float dtMs)
        {
            _missingPulse.Tick(dtMs);
        }

        public void Show()
        {
            _canvas.Measure();
            _missingPulse.Stop();
            _missingNote.gameObject.SetActive(false); // cada vez que se abre, sin el aviso de la vez anterior
            Refresh();
            _canvas.Canvas.gameObject.SetActive(true);
        }

        public void Hide()
        {
            _missingPulse.Stop();
            _canvas.Canvas.gameObject.SetActive(false);
        }

        /// <summary>Se invoca cuando se compra o equipa una artesanía (sincroniza tapas/adornos en vivo).</summary>
        public Action? CraftChanged { get; set; }

        private void OnRowPressed(int row, string itemId)
        {
            int missing = _rowMissing[row];
            if (missing > 0)
            {
                // En gris (sin saldo): nada se cobra; el toque responde con «Te faltan {n} semillas» (D-061; antes, un toque mudo).
                _missingPulse.Stop(); // la línea vuelve a su sitio antes de recolocarla
                _missingNote.text = UiText.MissingSeeds(missing);
                _missingNote.gameObject.SetActive(true);
                Layout();
                _missingPulse.Start(ReduceMotion?.Invoke() ?? false);
                return;
            }

            _missingPulse.Stop();
            _missingNote.gameObject.SetActive(false); // comprar o poner otra: el aviso de antes ya no vale
            bool changed = _service.IsOwned(itemId) ? _service.Equip(itemId) : _service.TryBuy(itemId);
            if (changed)
            {
                CraftChanged?.Invoke();
            }

            Refresh();
        }

        private void Refresh()
        {
            _title.text = PhaseCText.CraftTitle;
            _balance.text = Loc.Number(_service.Seeds);
            _missingPulse.Stop();
            for (int i = 0; i < CraftCatalog.All.Count; i++)
            {
                CraftItem item = CraftCatalog.All[i];
                _rowNames[i].text = PhaseCText.CraftName(item.Id);
                bool owned = _service.IsOwned(item.Id);
                bool equipped = _service.IsEquipped(item.Id);
                _rowMissing[i] = 0;
                if (equipped)
                {
                    _rowActionLabels[i].text = Loc.T(MarketText.Keys.SkinEquipped);
                    UiBuilder.SetEnabled(_rowActions[i].Button, false);
                }
                else if (owned)
                {
                    _rowActionLabels[i].text = Loc.T(MarketText.Keys.SkinEquip);
                    UiBuilder.SetEnabled(_rowActions[i].Button, true);
                }
                else
                {
                    _rowActionLabels[i].text = Loc.Number(item.PriceSeeds);
                    long missing = item.PriceSeeds - (long)_service.Seeds;
                    _rowMissing[i] = missing > 0 ? (int)Math.Min(missing, int.MaxValue) : 0;
                    UiBuilder.SetEnabled(_rowActions[i].Button, _rowMissing[i] == 0);
                    if (_rowMissing[i] > 0)
                    {
                        _rowActions[i].Button.interactable = true; // gris, pero el toque responde (OnRowPressed)
                    }
                }
            }

            Layout();
        }

        private void Layout()
        {
            float w = Mathf.Min(MaxPanelW, _canvas.Width - 32f);
            float inner = w - 32f;
            UiBuilder.Place(_titlePlate.rectTransform, 20f, 12f, w - 40f, 44f);
            float y = 62f;
            y += ModalKit.PlaceLine(_balance, 16f, y, inner, 20f) + 6f;
            if (_missingNote.gameObject.activeSelf)
            {
                y += ModalKit.PlaceLine(_missingNote, 16f, y, inner, 18f) + 4f;
            }

            for (int i = 0; i < _rowPlates.Length; i++)
            {
                UiBuilder.Place(_rowPlates[i].rectTransform, 16f, y, inner, RowH);
                UiBuilder.Place(_rowNames[i].rectTransform, 10f, 4f, inner - 116f, RowH - 8f);
                ModalKit.Place(_rowActions[i], inner - 102f, 2f, 94f);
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
