using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core
{
    /// <summary>주점 화면 표시(설계 177 §6) - 왼쪽 상대 목록, 고른 상대의 스탠딩, 네 버튼, 키워드 목록. 판단은 TavernPanel이 한다.</summary>
    public class TavernView : MonoBehaviour
    {
        /// <summary>정탐 중에 숨길 부분 - 루트는 정탐 화면을 함께 담고 있어 끌 수 없다.</summary>
        [SerializeField] private GameObject menu;
        [SerializeField] private Button exitButton;
        [SerializeField] private OptionRowList contacts;
        [SerializeField] private TMP_Text emptyLabel;
        [SerializeField] private GameObject figureRoot;
        [SerializeField] private Image figure;
        [SerializeField] private TMP_Text figureName;
        [SerializeField] private DialoguePortraitCatalog portraits;
        /// <summary>ProbeTopic 순서.</summary>
        [SerializeField] private Button[] topicButtons = Array.Empty<Button>();
        [SerializeField] private GameObject keywordPanel;
        [SerializeField] private OptionRowList keywords;
        [SerializeField] private Button keywordCloseButton;

        public void Bind(Action onExit, Action<ProbeTopic> onTopic)
        {
            Listen(exitButton, onExit);
            Listen(keywordCloseButton, HideKeywords);
            for (var i = 0; i < topicButtons.Length; i++)
            {
                var topic = (ProbeTopic)i;
                Listen(topicButtons[i], () => onTopic(topic));
            }
        }

        public void SetMenuVisible(bool visible) => menu.SetActive(visible);

        public void ShowContacts(IReadOnlyList<TavernContact> list, int selected, Action<int> onSelected)
        {
            contacts.Begin(keepScroll: true);
            for (var i = 0; i < list.Count; i++)
            {
                var index = i;
                contacts.Add(list[i].Name, i != selected, () => onSelected(index));   // 고른 줄은 눌린 상태로 보인다(숙소 탭과 같음)
            }
            contacts.End();
            emptyLabel.gameObject.SetActive(list.Count == 0);

            var hasSelection = selected >= 0;
            var state = hasSelection && list[selected].PortraitKey != SpeakerPresentation.NoPortrait
                ? new StandingState(true, list[selected].Name, SpeakerPresentation.ColorOf(list[selected].PersonId), true, portraitKey: list[selected].PortraitKey)
                : StandingState.Hidden;
            DialogueStageRenderer.SetStanding(figureRoot, figure, figureName, state, portraits);
        }

        public void SetTopicAvailable(ProbeTopic topic, bool available) => topicButtons[(int)topic].interactable = available;

        public void ShowKeywords(IReadOnlyList<(string Id, string Name)> list, Action<string> onChosen)
        {
            keywords.Begin();
            foreach (var (id, keywordName) in list) keywords.Add(keywordName, true, () => onChosen(id));
            keywords.End();
            keywordPanel.SetActive(true);
        }

        public void HideKeywords() => keywordPanel.SetActive(false);

        private static void Listen(Button button, Action action)
        {
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => action());
        }
    }
}
