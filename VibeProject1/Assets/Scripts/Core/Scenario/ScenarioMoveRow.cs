using System;

namespace Game.Core
{
    /// <summary>
    /// 시나리오 이동 한 줄(설계 138 §3). 출발·도착은 시스템상 마을(City 행)이고 표시만 '이동' 창 안에서 덮어쓴다 - 새 지점 종류를 만들지 않기 위해서다.
    /// 문자열 4종은 String 시트에서 Id로 붙는다. 빈칸이면 도시 실제 값을 쓴다.
    /// </summary>
    [Serializable]
    public class ScenarioMoveRow
    {
        public int Id;
        public int FromCityId;
        public int ToCityId;
        /// <summary>0이면 일반 계산(테이블 빈칸).</summary>
        public float DurationSeconds;
        public bool AllowRandomEncounters;
        public string FromIcon;
        public string ToIcon;
        public string Note;
        public string FromName;
        public string FromDescription;
        public string ToName;
        public string ToDescription;

        public bool HasFixedDuration => DurationSeconds > 0f;
    }
}
