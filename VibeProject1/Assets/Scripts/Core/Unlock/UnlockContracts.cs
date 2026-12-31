using System;

namespace Game.Core
{
    /// <summary>해금 여부 읽기(설계 137 §6.1). 숨김 규칙·시설 필터는 읽기만 하므로 조작 계약과 나눈다(ISP).</summary>
    public interface IUnlockReader
    {
        bool IsUnlocked(string key);
        /// <summary>해금 집합이나 모드가 바뀌면 발생한다.</summary>
        event Action Changed;
        /// <summary>키가 새로 해금될 때마다 발생한다 - 메뉴 강조(F 묶음 이후)용.</summary>
        event Action<string> Unlocked;
    }

    /// <summary>해금 표의 Highlight 열(설계 178 §5) - 시설 버튼을 처음 볼 때 강조할지.</summary>
    public interface IUnlockHighlightReader
    {
        bool IsHighlighted(string key);
    }

    /// <summary>해금 조작(설계 137 §6.1) - 새 게임 시작과 디버그 도구만 쓴다.</summary>
    public interface IUnlockControl
    {
        UnlockMode Mode { get; }
        void SetMode(UnlockMode mode);
        /// <summary>전부 잠근 뒤 조건으로 다시 판정한다(강제 잠금 표시도 지운다).</summary>
        void ResetToConditions();
        void ForceUnlock(string key);
        void ForceLock(string key);
    }
}
