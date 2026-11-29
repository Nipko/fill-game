#nullable enable
using System;
using AF.Economy;
using AF.LiveOps;
using AF.Localization;
using AF.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AF.UI
{
    /// <summary>
    /// Panel modal de «Encargos de TiTino» (T9): muestra los 3 encargos diarios locales con barra de avance, botón de cobro
    /// (+30 semillas c/u) y la fila de la Bolsita de TiTino al completar los 3 (+1 Morpho o +3 Marea). Sin asignaciones en Tick.
    /// </summary>
    public sealed class DailyQuestsPanel
    {
        public const int SortingOrder = 33;
        private const float MaxPanelW = 328f;
        private const float RowH = 60f;
        private const float Gap = 8f;

        private readonly OverlayCanvas _canvas;
        private readonly ProceduralArt _art;
        private readonly DailyQuestService _service;
        private readonly RectTransform _panel;
        private readonly Image _surface;
        private readonly TextMeshProUGUI _title;
        private readonly Image _titlePlate;
        private readonly Image[] _rowPlates = new Image[DailyQuestRecord.QuestCount];
        private readonly TextMeshProUGUI[] _rowLabels = new TextMeshProUGUI[DailyQuestRecord.QuestCount];
        private readonly TextMeshProUGUI[] _rowProgress = new TextMeshProUGUI[DailyQuestRecord.QuestCount];
        private readonly ReliefParts[] _claimButtons = new ReliefParts[DailyQuestRecord.QuestCount];
        private readonly TextMeshProUGUI[] _claimLabels = new TextMeshProUGUI[DailyQuestRecord.QuestCount];
        private readonly ReliefParts _bonusButton;
        private readonly TextMeshProUGUI _bonusLabel;
        private readonly ReliefParts _closeButton;
        private int _maxLevel;

        public DailyQuestsPanel(Transform host, ProceduralArt art, DailyQuestService service, Action onClose)
        {
            _art = art ?? throw new ArgumentNullException(nameof(art));
            _service = service ?? throw new ArgumentNullException(nameof(service));
            if (onClose == null)
            {
                throw new ArgumentNullException(nameof(onClose));
            }

            _canvas = new OverlayCanvas("DailyQuestsCanvas", host, SortingOrder);
            ModalKit.Dim("Dim", _canvas.Root, 0.55f);
            _panel = ModalKit.Card("QuestsPanel", _canvas.Root, art, out _surface);
            _title = ModalKit.Header(_panel, art, PhaseCText.QuestTitle, out _titlePlate);

            for (int i = 0; i < DailyQuestRecord.QuestCount; i++)
            {
                int idx = i;
                _rowPlates[i] = UiBuilder.Image("QuestRow" + i, _panel, art.RoundedRect, new Color(Palette.UiPaper.r, Palette.UiPaper.g, Palette.UiPaper.b, 0.94f));
                _rowLabels[i] = UiBuilder.Label("Label" + i, _rowPlates[i].transform, TextStyle.PlainBold, string.Empty, 14f, Palette.UiInk, TextAlignmentOptions.MidlineLeft);
                _rowProgress[i] = UiBuilder.Label("Prog" + i, _rowPlates[i].transform, TextStyle.Body, string.Empty, 13f, Palette.UiWood, TextAlignmentOptions.MidlineLeft);
                _claimButtons[i] = ModalKit.Cta("Claim" + i, _rowPlates[i].transform, art.CtaLeaf, TextStyle.CtaLeaf, string.Empty, 14f, () => OnClaimQuest(idx), out _claimLabels[i]);
            }

            _bonusButton = ModalKit.Cta("BonusBag", _panel, art.CtaWood, TextStyle.CtaWater, string.Empty, 16f, OnClaimBonus, out _bonusLabel);
            _closeButton = ModalKit.Cta("Close", _panel, art.CtaLeafLarge, TextStyle.CtaLeaf, LogbookText.Plain(LogbookText.Keys.Close), 20f, onClose, out _);
            _canvas.Canvas.gameObject.SetActive(false);
        }

        public bool Visible => _canvas.Canvas.gameObject.activeSelf;

        public Button CloseButton => _closeButton.Button;

        public Button ClaimButton(int index) => _claimButtons[index].Button;

        public Button BonusButton => _bonusButton.Button;

        public void Show(int maxLevel)
        {
            _maxLevel = maxLevel;
            _canvas.Measure();
            Refresh();
            _canvas.Canvas.gameObject.SetActive(true);
        }

        public void Hide()
        {
            _canvas.Canvas.gameObject.SetActive(false);
        }

        private void OnClaimQuest(int index)
        {
            if (_service.TryClaimQuest(_maxLevel, index) > 0)
            {
                Refresh();
            }
        }

        private void OnClaimBonus()
        {
            if (!_service.TryClaimBonus().IsZero)
            {
                Refresh();
            }
        }

        private void Refresh()
        {
            _title.text = PhaseCText.QuestTitle;
            DailyQuestSnapshot snap = _service.Peek(_maxLevel);
            for (int i = 0; i < DailyQuestRecord.QuestCount; i++)
            {
                DailyQuestDef q = snap.Quests[i];
                _rowLabels[i].text = PhaseCText.QuestLabel(q.Kind, q.Target);
                _rowProgress[i].text = PhaseCText.QuestProgress(snap.Progress[i], q.Target);
                bool canClaim = snap.CanClaimQuest(i);
                bool claimed = snap.IsClaimed(i);
                _claimLabels[i].text = claimed ? LogbookText.Plain(DailyText.Keys.Sealed) : LogbookText.Seeds(q.RewardSeeds);
                UiBuilder.SetEnabled(_claimButtons[i].Button, canClaim);
            }

            bool canBonus = snap.CanClaimBonus;
            string bagText = canBonus
                ? PhaseCText.QuestBagReady
                : (snap.BonusReward.Get(BoosterKind.Hint) > 0
                    ? LogbookText.Units(LogbookText.Keys.ItemHint, snap.BonusReward.Get(BoosterKind.Hint))
                    : LogbookText.Units(LogbookText.Keys.ItemUndo, snap.BonusReward.Get(BoosterKind.Undo)));
            _bonusLabel.text = snap.BonusClaimed ? LogbookText.Plain(DailyText.Keys.Sealed) : bagText;
            UiBuilder.SetEnabled(_bonusButton.Button, canBonus);
            Layout();
        }

        private void Layout()
        {
            float w = Mathf.Min(MaxPanelW, _canvas.Width - 32f);
            float inner = w - 32f;
            UiBuilder.Place(_titlePlate.rectTransform, 20f, 12f, w - 40f, 44f);
            float y = 68f;
            for (int i = 0; i < DailyQuestRecord.QuestCount; i++)
            {
                UiBuilder.Place(_rowPlates[i].rectTransform, 16f, y, inner, RowH);
                UiBuilder.Place(_rowLabels[i].rectTransform, 10f, 6f, inner - 110f, 24f);
                UiBuilder.Place(_rowProgress[i].rectTransform, 10f, 32f, inner - 110f, 20f);
                ModalKit.Place(_claimButtons[i], inner - 96f, 6f, 88f);
                y += RowH + Gap;
            }

            ModalKit.Place(_bonusButton, 36f, y, w - 72f);
            y += ModalKit.HeightOf(_bonusButton) + 10f;
            ModalKit.Place(_closeButton, 36f, y, w - 72f);
            y += ModalKit.HeightOf(_closeButton) + 22f;
            float x = (_canvas.Width - w) * 0.5f;
            float top = Mathf.Max(48f, (_canvas.Height - y) * 0.5f);
            ModalKit.Size(_panel, _surface, _art, x, top, w, y);
        }

        private static string QuestLabel(DailyQuestKind kind, int target)
        {
            switch (kind)
            {
                case DailyQuestKind.PlayDailyChallenge: return DailyText.Title;
                case DailyQuestKind.WinLevels: return UiText.Level(target);
                default: return LogbookText.Plain(LogbookText.Keys.Title);
            }
        }
    }
}
