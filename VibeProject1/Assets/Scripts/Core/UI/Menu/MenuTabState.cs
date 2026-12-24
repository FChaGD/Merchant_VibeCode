using System;
using System.Collections.Generic;

namespace Game.Core
{
    public enum MenuTab
    {
        System,
        Info,
        Knowledge,
    }

    /// <summary>
    /// 메뉴 탭 규칙(기획 135 §5.1): 강조된 탭이 있으면 그 탭으로 한 번 열고, 평소에는 마지막으로 열었던 탭으로 연다. 잠긴 탭은 보이지 않는다.
    /// 강조는 탭이 해금되거나 내용이 갱신되면 생긴다(기획 158 §3.4). 여러 탭이 함께 갱신될 수 있어 목록으로 들고, 가장 나중 것으로 연다.
    /// </summary>
    public sealed class MenuTabState
    {
        private readonly Func<string, bool> isUnlocked;
        private readonly List<MenuTab> highlighted = new();
        private MenuTab last = MenuTab.System;

        public MenuTabState(Func<string, bool> isUnlocked) => this.isUnlocked = isUnlocked;

        /// <summary>강조 중이고 아직 보지 않은 탭인지. 그 탭을 보거나 메뉴를 닫으면 지워진다.</summary>
        public bool IsHighlighted(MenuTab tab) => highlighted.Contains(tab) && IsVisible(tab);

        public bool IsVisible(MenuTab tab) => UnlockKeyOf(tab) is not { } key || isUnlocked(key);

        /// <summary>새로 해금된 키가 메뉴 탭이면 강조 대상으로 기억한다.</summary>
        public bool TryHighlight(string unlockedKey)
        {
            if (string.IsNullOrEmpty(unlockedKey)) return false;
            foreach (MenuTab tab in Enum.GetValues(typeof(MenuTab)))
            {
                if (UnlockKeyOf(tab) != unlockedKey) continue;
                Highlight(tab);
                return true;
            }
            return false;
        }

        /// <summary>탭을 강조 대상으로 기억한다. 아직 잠긴 탭이면 false - 해금될 때 강조한다.</summary>
        public bool Highlight(MenuTab tab)
        {
            highlighted.Remove(tab);
            highlighted.Add(tab);
            return IsVisible(tab);
        }

        public void ClearHighlights() => highlighted.Clear();

        public MenuTab ResolveOpenTab()
        {
            var index = highlighted.FindLastIndex(IsVisible);
            if (index >= 0) last = highlighted[index];
            if (!IsVisible(last)) last = MenuTab.System;
            highlighted.Remove(last);
            return last;
        }

        public void Select(MenuTab tab)
        {
            last = tab;
            highlighted.Remove(tab);
        }

        public void Reset()
        {
            last = MenuTab.System;
            highlighted.Clear();
        }

        private static string UnlockKeyOf(MenuTab tab) => tab switch
        {
            MenuTab.Info => UnlockKeys.MenuInfoTab,
            MenuTab.Knowledge => UnlockKeys.MenuKnowledgeTab,
            _ => null,
        };
    }
}
