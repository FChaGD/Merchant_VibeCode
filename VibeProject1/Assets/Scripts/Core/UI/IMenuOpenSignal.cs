using System;

namespace Game.Core
{
    /// <summary>메뉴 화면이 열려 있음(설계 143 §5). 기존 두 축 신호(IUIVisibilitySignal)와 나눈 이유: 메뉴는 Hub·Field UI 숨김 규칙과 무관하다.</summary>
    public interface IMenuOpenSignal
    {
        bool IsMenuOpen { get; }
        event Action<bool> MenuOpenChanged;
    }
}
