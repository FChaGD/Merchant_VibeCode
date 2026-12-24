using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>메뉴 화면 규칙(설계 143 §8) - 패널 채널 독립, 탭 선택, 게임 정지.</summary>
    public class MenuTests
    {
        private sealed class FakePanel : IUIPanel
        {
            public string PanelId { get; }
            public int CloseCount { get; private set; }
            public FakePanel(string id) => PanelId = id;
            public void Open() { }
            public void Close() => CloseCount++;
        }

        private sealed class FakeSignal : IMenuOpenSignal
        {
            public bool IsMenuOpen { get; private set; }
            public event Action<bool> MenuOpenChanged;
            public void Set(bool open)
            {
                IsMenuOpen = open;
                MenuOpenChanged?.Invoke(open);
            }
        }

        private sealed class FakeInput : IInputSuspender
        {
            public readonly List<bool> Calls = new();
            public void SetSuspended(bool suspended) => Calls.Add(suspended);
        }

        [Test]
        public void OpenMenu_KeepsOtherPanels_AndSurvivesSceneReset()
        {
            var router = new PanelRouter();
            var popup = new FakePanel("P");
            var screen = new FakePanel("S");
            router.RegisterPopupPanel(popup);
            router.RegisterScreenPanel(screen);
            router.RegisterMenuPanel(new FakePanel("M"));
            router.Open("S");
            router.Open("P");

            router.Open("M");

            Assert.AreEqual(0, popup.CloseCount + screen.CloseCount);
            Assert.IsTrue(router.IsModalPopupOpen && router.IsScreenOpen && router.IsMenuOpen);

            router.Reset();
            Assert.IsTrue(router.IsMenuOpen, "메뉴 화면은 씬과 함께 사라지지 않는다");
            router.Close("M");
            Assert.IsFalse(router.IsMenuOpen);
        }

        [Test]
        public void Tab_HighlightedOpensOnce_ThenLastSelected()
        {
            var tabs = new MenuTabState(_ => true);
            Assert.AreEqual(MenuTab.System, tabs.ResolveOpenTab());

            Assert.IsTrue(tabs.TryHighlight(UnlockKeys.MenuKnowledgeTab));
            Assert.AreEqual(MenuTab.Knowledge, tabs.ResolveOpenTab());
            Assert.IsTrue(tabs.TryHighlight(UnlockKeys.MenuInfoTab));
            Assert.AreEqual(MenuTab.Info, tabs.ResolveOpenTab());
            Assert.IsFalse(tabs.IsHighlighted(MenuTab.Info));

            tabs.Select(MenuTab.System);
            Assert.AreEqual(MenuTab.System, tabs.ResolveOpenTab());
        }

        [Test]
        public void Tab_LockedIsHidden_AndNeverOpened()
        {
            var unlocked = true;
            var tabs = new MenuTabState(_ => unlocked);
            tabs.Select(MenuTab.Info);
            unlocked = false;

            Assert.IsFalse(tabs.IsVisible(MenuTab.Info));
            Assert.IsTrue(tabs.IsVisible(MenuTab.System));
            Assert.AreEqual(MenuTab.System, tabs.ResolveOpenTab());
        }

        [Test]
        public void Tab_OtherUnlockKey_DoesNotHighlight_AndResetClears()
        {
            var tabs = new MenuTabState(_ => true);
            Assert.IsFalse(tabs.TryHighlight(UnlockKeys.Formation));
            Assert.IsFalse(tabs.TryHighlight(null), "해금 키가 없는 시스템 탭이 빈 키에 걸리지 않는다");

            tabs.TryHighlight(UnlockKeys.MenuInfoTab);
            tabs.Reset();
            Assert.IsFalse(tabs.IsHighlighted(MenuTab.Info));
            Assert.AreEqual(MenuTab.System, tabs.ResolveOpenTab());
        }

        [Test]
        public void Tab_TwoUpdated_OpensLatest_AndKeepsOtherHighlightedUntilSeen()
        {
            var tabs = new MenuTabState(_ => true);
            Assert.IsTrue(tabs.Highlight(MenuTab.Info));
            Assert.IsTrue(tabs.Highlight(MenuTab.Knowledge));

            Assert.AreEqual(MenuTab.Knowledge, tabs.ResolveOpenTab());
            Assert.IsTrue(tabs.IsHighlighted(MenuTab.Info));
            tabs.Select(MenuTab.Info);
            Assert.IsFalse(tabs.IsHighlighted(MenuTab.Info));

            tabs.Highlight(MenuTab.Knowledge);
            tabs.ClearHighlights();
            Assert.AreEqual(MenuTab.Info, tabs.ResolveOpenTab(), "메뉴를 닫으면 강조가 지워져 마지막 탭으로 연다");
        }

        [Test]
        public void Tab_UpdatedWhileLocked_IsNotShown()
        {
            var unlocked = false;
            var tabs = new MenuTabState(_ => unlocked);
            Assert.IsFalse(tabs.Highlight(MenuTab.Info));
            Assert.IsFalse(tabs.IsHighlighted(MenuTab.Info));
            Assert.AreEqual(MenuTab.System, tabs.ResolveOpenTab());
            unlocked = true;
            Assert.IsTrue(tabs.IsHighlighted(MenuTab.Info));
        }

        [Test]
        public void Pause_RestoresPreviousScale_AndSuspendsInput()
        {
            var signal = new FakeSignal();
            var input = new FakeInput();
            var scale = 10f; // 디버그 배속
            var pause = new MenuPauseController(signal, input, () => scale, value => scale = value);

            signal.Set(true);
            Assert.AreEqual(0f, scale);
            signal.Set(false);
            Assert.AreEqual(10f, scale);
            CollectionAssert.AreEqual(new[] { true, false }, input.Calls);

            signal.Set(true);
            pause.Dispose();
            Assert.AreEqual(10f, scale, "열린 채 정리돼도 게임이 멈춘 채 남지 않는다");
        }
    }
}
