using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core
{
    /// <summary>제시 창(설계 177 §5). 금전 제시는 금액과 가치 있는 아이템, 나머지 행동은 "말로 한다"와 아이템을 보인다. 고른 것은 바로 제시한다.</summary>
    public class ProbeOfferView : MonoBehaviour
    {
        [SerializeField] private TMP_Text title;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button talkButton;
        [SerializeField] private GameObject moneyRow;
        [SerializeField] private TMP_Text amountLabel;
        /// <summary>금액 조절 버튼과 같은 순서의 증감.</summary>
        [SerializeField] private Button[] stepButtons = Array.Empty<Button>();
        [SerializeField] private int[] steps = Array.Empty<int>();
        [SerializeField] private Button moneyButton;
        [SerializeField] private OptionRowList items;
        [SerializeField] private TMP_Text emptyLabel;

        private int amount;
        private int maxAmount;

        public void Show(string heading, bool isMoney, int ownedMoney, IReadOnlyList<ProbeOfferItem> list, Action<ProbeOffer> onOffer, Action onClosed)
        {
            title.text = heading;
            Listen(closeButton, onClosed);
            talkButton.gameObject.SetActive(!isMoney);
            Listen(talkButton, () => onOffer(ProbeOffer.Talk));
            moneyRow.SetActive(isMoney);
            maxAmount = ownedMoney;
            SetAmount(Math.Min(1, maxAmount));
            for (var i = 0; i < stepButtons.Length; i++)
            {
                var step = steps[i];
                Listen(stepButtons[i], () => SetAmount(amount + step));
            }
            Listen(moneyButton, () => onOffer(ProbeOffer.Money(amount)));

            items.Begin();
            foreach (var item in list)
            {
                var id = item.ItemId;
                var warning = item.Quests.Count > 0 ? $"\n{InventoryDiscardWarning.QuestCargoLine(item.Quests)}" : string.Empty;
                items.Add($"{item.Name} ×{item.Count}{warning}", true, () => onOffer(ProbeOffer.Item(id)));
            }
            items.End();
            emptyLabel.gameObject.SetActive(list.Count == 0);
            gameObject.SetActive(true);
        }

        public void Hide() => gameObject.SetActive(false);

        private void SetAmount(int value)
        {
            amount = Math.Clamp(value, Math.Min(1, maxAmount), maxAmount);
            amountLabel.text = $"{amount:N0} Dr";
            moneyButton.interactable = amount > 0;
        }

        private static void Listen(Button button, Action action)
        {
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => action());
        }
    }
}
