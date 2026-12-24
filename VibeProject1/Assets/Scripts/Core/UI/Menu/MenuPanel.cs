using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core
{
    /// <summary>
    /// 메뉴 화면(설계 143). 콘텐츠 씬이 아니라 Bootstrap에 화면이 하나만 있어, 씬별 배선이 아니라 UIManager가 초기화 때 한 번 등록한다.
    /// 게임 정지는 이 패널이 아니라 "메뉴가 열려 있음" 신호를 받는 MenuPauseController가 맡는다.
    /// </summary>
    public class MenuPanel : MonoBehaviour, IUIPanel, INewGameReset
    {
        [Serializable]
        public struct TabElements
        {
            public MenuTab Tab;
            public Button Button;
            public CanvasGroup ButtonGroup;
            public GameObject Page;
            /// <summary>정보·지식 탭 화면. 다른 탭은 null.</summary>
            public JournalPageView Journal;
            /// <summary>탭 버튼 강조 - 두 탭이 함께 갱신됐을 때 아직 보지 않은 쪽을 알린다. 다른 탭은 null.</summary>
            public MenuButtonHighlightView Highlight;
            /// <summary>안 본 항목이 남은 탭 표시. 다른 탭은 null.</summary>
            public GameObject NewIcon;
        }

        private const float UnselectedTabAlpha = 0.6f;

        [SerializeField] private GameObject root;
        [SerializeField] private List<TabElements> tabs = new();
        [SerializeField] private Button closeButton;
        [SerializeField] private Button quitButton;
        [SerializeField] private ConfirmDialogView quitConfirm;
        [SerializeField] private MenuButtonView menuButton;
        [SerializeField] private MenuButtonHighlightView highlight;

        private MenuTabState state;
        private IPanelNavigator navigator;
        private IUnlockReader unlocks;
        private IJournalReader journal;
        private IJournalSeenState seenState;

        public string PanelId => UIPanelIds.Menu;
        public int NewGameResetOrder => NewGameResetOrders.Default;

        public void RegisterMenuUI(IPanelNavigator navigator, IUnlockReader unlocks, IJournalReader journal, IJournalSeenState seenState)
        {
            this.navigator = navigator;
            this.unlocks = unlocks;
            this.journal = journal;
            this.seenState = seenState;
            state = new MenuTabState(key => unlocks == null || unlocks.IsUnlocked(key));
            if (unlocks != null) unlocks.Unlocked += HandleUnlocked;
            if (journal != null) journal.Updated += HandleJournalUpdated;
            menuButton.Clicked += HandleMenuClicked;
            closeButton.onClick.AddListener(HandleCloseClicked);
            quitButton.onClick.AddListener(HandleQuitClicked);
            foreach (var tab in tabs)
            {
                var id = tab.Tab;
                tab.Button.onClick.AddListener(() => Show(id));
            }
        }

        public void Open()
        {
            highlight.Stop();
            root.SetActive(true);
            foreach (var tab in tabs) tab.Button.gameObject.SetActive(state.IsVisible(tab.Tab));
            Show(state.ResolveOpenTab());
            foreach (var tab in tabs) if (tab.Highlight != null && state.IsHighlighted(tab.Tab)) tab.Highlight.Play();
        }

        // Close()는 표시/숨김만 한다. 닫기 버튼은 이 메서드를 직접 부르지 않고 UIManager.Close(PanelId)에 위임한다.
        public void Close()
        {
            quitConfirm.Hide();
            StopTabHighlights();
            state?.ClearHighlights();
            root.SetActive(false);
        }

        public void ResetForNewGame()
        {
            state?.Reset();
            StopTabHighlights();
            foreach (var tab in tabs) if (tab.Journal != null) tab.Journal.ResetSelection();
            highlight.Stop();
        }

        private void Show(MenuTab selected)
        {
            state.Select(selected);
            foreach (var tab in tabs) if (tab.Tab == selected && tab.Highlight != null) tab.Highlight.Stop();
            foreach (var tab in tabs)
            {
                tab.Page.SetActive(tab.Tab == selected);
                tab.ButtonGroup.alpha = tab.Tab == selected ? 1f : UnselectedTabAlpha;
                if (tab.Tab == selected && tab.Journal != null) tab.Journal.Show(ReadJournal(selected), IsUnseen, HandleEntrySeen);
            }
            RefreshNewIcons();
        }

        private bool IsUnseen(string entryId) => seenState != null && seenState.IsUnseen(entryId);

        private void HandleEntrySeen(string entryId)
        {
            seenState?.MarkSeen(entryId);
            RefreshNewIcons();
        }

        private void RefreshNewIcons()
        {
            foreach (var tab in tabs) if (tab.NewIcon != null) tab.NewIcon.SetActive(seenState != null && seenState.HasUnseen(JournalTabOf(tab.Tab)));
        }

        private static JournalTab JournalTabOf(MenuTab tab) => tab == MenuTab.Knowledge ? JournalTab.Knowledge : JournalTab.Info;

        private IReadOnlyList<JournalSection> ReadJournal(MenuTab tab) =>
            journal != null ? journal.Read(JournalTabOf(tab)) : Array.Empty<JournalSection>();

        private void HandleUnlocked(string key)
        {
            if (state.TryHighlight(key)) highlight.Play();
        }

        private void HandleJournalUpdated(JournalTab tab)
        {
            if (state.Highlight(tab == JournalTab.Knowledge ? MenuTab.Knowledge : MenuTab.Info)) highlight.Play();
        }

        private void StopTabHighlights()
        {
            foreach (var tab in tabs) if (tab.Highlight != null) tab.Highlight.Stop();
        }

        private void HandleMenuClicked() => navigator.Open(PanelId);
        private void HandleCloseClicked() => navigator.Close(PanelId);
        private void HandleQuitClicked() => quitConfirm.Show("게임을 종료하시겠습니까?", "종료", "취소", Application.Quit, null);

        private void OnDestroy()
        {
            if (unlocks != null) unlocks.Unlocked -= HandleUnlocked;
            if (journal != null) journal.Updated -= HandleJournalUpdated;
            if (menuButton != null) menuButton.Clicked -= HandleMenuClicked;
        }
    }
}
