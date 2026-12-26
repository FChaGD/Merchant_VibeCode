using System.Collections.Generic;

namespace Game.Core.Editor
{
    public enum BattleBatchOutcome { Victory, Defeat, Unfinished }

    /// <summary>한 판의 결과. 캐릭터별 배열은 BattleBatchScenarioResult.Characters와 같은 순서다.</summary>
    public sealed class BattleBatchRecord
    {
        public int Seed;
        public BattleBatchOutcome Outcome;
        public BattleDefeatCause DefeatCause;
        public float Seconds;
        public string EnemyType;
        public int EnemyCount;
        public int EnemiesFled;
        public bool[] Died;
        public bool[] Fled;
        public float[] HpRatio;
        public int WagonsDestroyed;
        public int FacilitiesDestroyed;
        public BattleBatchOverlapMeter Overlap;
        public BattleBatchOverlapCauses OverlapCauses;
        public BattleBatchMotionMeter Motion;
    }

    public sealed class BattleBatchScenarioResult
    {
        public string Name;
        public string Settings;
        public readonly List<string> Characters = new();
        public readonly List<BattleBatchRecord> Records = new();
    }
}
