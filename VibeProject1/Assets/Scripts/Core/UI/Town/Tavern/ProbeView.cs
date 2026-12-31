using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core
{
    /// <summary>
    /// 정탐 화면 표시(설계 177 §6) - 대사창·스탠딩·선택지와 행동·이전·중단 버튼.
    /// 대사 하나가 대본 하나라 대사가 바뀔 때마다 대본이 끝나고 한 프레임 뒤 다음 대본이 시작한다. 그 사이 화면을 비우면 깜빡이므로, 대본 끝의 숨김은 무시하고 스탠딩은 다음 줄이 올 때 함께 바꾼다.
    /// 창을 켜고 끄는 것은 TavernPanel이 한다.
    /// </summary>
    public class ProbeView : MonoBehaviour, IProbeView
    {
        [Serializable]
        public struct Standing
        {
            public GameObject Root;
            public Image Figure;
            public TMP_Text Name;
        }

        [SerializeField] private GameObject body;
        [SerializeField] private FieldDialogueClickCatcher clickCatcher;
        [SerializeField] private DialogueWindowView windows;
        /// <summary>DialogueSide 순서.</summary>
        [SerializeField] private Standing[] standings = Array.Empty<Standing>();
        [SerializeField] private DialoguePortraitCatalog portraits;
        [SerializeField] private OptionRowList options;
        /// <summary>ProbeAction 순서.</summary>
        [SerializeField] private Button[] actionButtons = Array.Empty<Button>();
        [SerializeField] private Button backButton;
        [SerializeField] private Button interruptButton;

        private readonly StandingState[] pending = new StandingState[3];

        public event Action Clicked;

        public bool IsAvailable => this != null;

        public void Bind(Action<ProbeAction> onAction, Action onBack, Action onInterrupt)
        {
            for (var i = 0; i < actionButtons.Length; i++)
            {
                var action = (ProbeAction)i;
                actionButtons[i].onClick.RemoveAllListeners();
                actionButtons[i].onClick.AddListener(() => onAction(action));
            }
            backButton.onClick.RemoveAllListeners();
            backButton.onClick.AddListener(() => onBack());
            interruptButton.onClick.RemoveAllListeners();
            interruptButton.onClick.AddListener(() => onInterrupt());
        }

        /// <summary>정탐을 시작하거나 끝낼 때. 켤 때 지난 정탐의 대사와 인물을 비운다.</summary>
        public void SetShown(bool shown)
        {
            gameObject.SetActive(shown);
            if (!shown) return;
            body.SetActive(true);
            options.Clear();
            Array.Clear(pending, 0, pending.Length);
            windows.SetWindow(DialogueWindow.Speech, false);
            SetBubble(string.Empty, string.Empty);
            windows.SetContinueMarker(false);
        }

        public void SetButtons(IProbeControl control)
        {
            for (var i = 0; i < actionButtons.Length; i++) actionButtons[i].interactable = control.CanUse((ProbeAction)i);
            backButton.interactable = control.CanGoBack;
            interruptButton.interactable = control.CanInterrupt;
        }

        public void SetVisible(bool visible) { }
        public void SetWindow(DialogueWindow window, bool emphasis) => windows.SetWindow(window, emphasis);

        public void SetBubble(string speakerName, string text)
        {
            for (var i = 0; i < standings.Length; i++) DialogueStageRenderer.SetStanding(standings[i].Root, standings[i].Figure, standings[i].Name, pending[i], portraits);
            windows.SetBubble(speakerName, text);
        }

        public void SetVisibleCharacters(int count) => windows.SetVisibleCharacters(count);
        public void SetContinueMarker(bool shown) => windows.SetContinueMarker(shown);
        public void SetStanding(DialogueSide side, StandingState state) => pending[(int)side] = state;

        public void ShowOptions(IReadOnlyList<DialogueOptionData> list, Action<int> onChosen)
        {
            options.Begin();
            foreach (var option in list)
            {
                var index = option.Index;
                options.Add(option.IsAvailable || option.LockText.Length == 0 ? option.Text : $"{option.Text} ({option.LockText})", option.IsAvailable, () => onChosen(index));
            }
            options.End();
        }

        public void SetOptionTimeRemaining(float fraction01) { }   // 정탐 선택지는 제한시간이 없다
        public void HideOptions() => options.Clear();

        private void OnEnable() => clickCatcher.Clicked += RaiseClicked;
        private void OnDisable() => clickCatcher.Clicked -= RaiseClicked;
        private void RaiseClicked() => Clicked?.Invoke();
    }
}
