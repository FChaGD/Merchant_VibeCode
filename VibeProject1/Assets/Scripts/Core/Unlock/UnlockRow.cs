using System;

namespace Game.Core
{
    /// <summary>Unlock.xlsx 한 행(설계 137 §5.1). Unlock·String 시트를 Id로 합친 값이다. 빈 Condition = 조건 미정(조건 모드에서 잠긴 채 유지).</summary>
    [Serializable]
    public class UnlockRow
    {
        public int Id;
        public string Key;
        public string Panel;
        public string Condition;
        public string Note;
        public string Name;
        public string Description;
    }
}
