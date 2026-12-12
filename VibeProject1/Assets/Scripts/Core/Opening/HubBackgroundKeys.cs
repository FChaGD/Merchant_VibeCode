using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>대본 `bg` 명령과 Hub 배경 목록이 함께 쓰는 키. 인스톨러(그림 연결)와 대본 검증이 같은 목록을 봐서, 오타가 실행 중 경고가 아니라 검증 오류가 되게 한다.</summary>
    public static class HubBackgroundKeys
    {
        public const string Black = "black";
        public const string Forest = "forest";
        public const string Village = "village";
        public const string VillageNight = "village_night";
        public const string Inn = "inn";
        public const string InnNight = "inn_night";

        public static readonly IReadOnlyList<string> All = new[] { Black, Forest, Village, VillageNight, Inn, InnNight };

        public static bool IsKnown(string key)
        {
            foreach (var known in All) if (known == key) return true;
            return false;
        }
    }
}
