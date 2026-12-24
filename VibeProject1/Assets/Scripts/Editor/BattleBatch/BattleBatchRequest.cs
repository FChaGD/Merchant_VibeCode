using System;
using System.Collections.Generic;

namespace Game.Core.Editor
{
    /// <summary>
    /// 전투 반복 실행 조건 파일(설계 160 §4). 조건을 바꿀 때 재컴파일하지 않도록 코드가 아니라 JSON으로 받는다.
    /// 비워 둔 값은 게임과 같은 기본값(무작위 적·카탈로그 기본 지시)이다. JsonUtility는 모르는 키를 조용히 무시하므로 결과 파일에 실제 적용값을 적는다.
    /// </summary>
    [Serializable]
    public class BattleBatchRequest
    {
        /// <summary>첫 판의 난수 시작값. n번째 판은 seed + n - 특정 판만 다시 돌리려면 그 값을 seed로, battles를 1로 둔다.</summary>
        public int seed = 1000;
        public int battles = 200;
        public List<BattleBatchScenario> scenarios = new();
    }

    [Serializable]
    public class BattleBatchScenario
    {
        public string name;
        public List<BattleBatchUnit> units = new();
        /// <summary>적 종류 Id. 비우면 게임처럼 종류와 수를 모두 무작위로 고른다.</summary>
        public string enemyType;
        /// <summary>적 수. 0이면 그 종류의 테이블 범위에서 무작위.</summary>
        public int enemyCount;
        public BattleBatchParty party = new();
        public List<BattleBatchRole> roles = new();
    }

    /// <summary>캐릭터 Id 또는 마차·시설 종류 Id와 자리. 자리는 정비창 판 가운데 칸을 (0, 0)으로 본 칸 차이다.</summary>
    [Serializable]
    public class BattleBatchUnit
    {
        public string id;
        public int column;
        public int row;
    }

    [Serializable]
    public class BattleBatchParty
    {
        public string recognition;
        public string radius;
        public string pursuit;
    }

    [Serializable]
    public class BattleBatchRole
    {
        public string roleGroup;
        public string targetPriority;
        public string positioning;
        public string selfPreservation;
    }
}
