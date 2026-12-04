using System;

namespace Game.Core
{
    public enum MenuTab
    {
        System,
        Info,
    }

    /// <summary>메뉴 탭 규칙(기획 135 §5.1): 강조된 탭이 있으면 그 탭으로 한 번 열고, 평소에는 마지막으로 열었던 탭으로 연다. 잠긴 탭은 보이지 않는다.</summary>
    public sealed class MenuTabState
    {
        private readonly Func<string, bool> isUnlocked;
        private MenuTab last = MenuTab.System;

        public MenuTabState(Func<string, bool> isUnlocked) => this.isUnlocked = isUnlocked;

        /// <summary>강조 중인 탭. 메뉴를 열면 지워진다.</summary>
        public MenuTab? Highlighted { get; private set; }

        public bool IsVisible(MenuTab tab) => UnlockKeyOf(tab) is not { } key || isUnlocked(key);

        /// <summary>새로 해금된 키가 메뉴 탭이면 강조 대상으로 기억한다.</summary>
        public bool TryHighlight(string unlockedKey)
        {
            if (string.IsNullOrEmpty(unlockedKey)) return false;
            foreach (MenuTab tab in Enum.GetValues(typeof(MenuTab)))
            {
                if (UnlockKeyOf(tab) != unlockedKey) continue;
                Highlighted = tab;
                return true;
            }
            return false;
        }

        public MenuTab ResolveOpenTab()
        {
            if (Highlighted is { } highlighted && IsVisible(highlighted)) last = highlighted;
            Highlighted = null;
            if (!IsVisible(last)) last = MenuTab.System;
            return last;
        }

        public void Select(MenuTab tab) => last = tab;

        public void Reset()
        {
            last = MenuTab.System;
            Highlighted = null;
        }

        private static string UnlockKeyOf(MenuTab tab) => tab == MenuTab.Info ? UnlockKeys.MenuInfoTab : null;
    }
}
