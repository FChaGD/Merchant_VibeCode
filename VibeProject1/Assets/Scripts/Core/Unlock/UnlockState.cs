using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>
    /// 모드 + 해금된 키 집합(설계 137 §6.2·§6.3). 해금은 일방향이다 - 조건이 나중에 거짓이 돼도 다시 잠그지 않는다(스토리 진행은 되돌아가지 않음).
    /// 디버그 강제 잠금 키는 다음 초기화까지 조건으로 다시 열지 않는다 - 잠금 상태를 화면에서 확인하기 위해서다.
    /// </summary>
    public sealed class UnlockState
    {
        private readonly HashSet<string> unlocked = new();
        private readonly HashSet<string> forcedLocked = new();

        public UnlockMode Mode { get; private set; } = UnlockMode.AllUnlocked;

        public IReadOnlyCollection<string> UnlockedKeys => unlocked;

        public bool IsUnlocked(string key) => Mode == UnlockMode.AllUnlocked || (key != null && unlocked.Contains(key));

        public void SetMode(UnlockMode mode)
        {
            Mode = mode;
            if (mode == UnlockMode.Conditional) ClearForConditions();
        }

        public void ClearForConditions()
        {
            unlocked.Clear();
            forcedLocked.Clear();
        }

        /// <summary>새로 열렸으면 true. 강제 잠금 키는 거부한다.</summary>
        public bool TryUnlock(string key)
        {
            if (key == null || forcedLocked.Contains(key)) return false;
            return unlocked.Add(key);
        }

        public void ForceUnlock(string key)
        {
            forcedLocked.Remove(key);
            unlocked.Add(key);
        }

        public void ForceLock(string key)
        {
            unlocked.Remove(key);
            forcedLocked.Add(key);
        }
    }
}
