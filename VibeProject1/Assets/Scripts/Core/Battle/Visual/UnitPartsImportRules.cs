namespace Game.Core
{
    /// <summary>
    /// 파츠 가져오기(Import Unit Parts)의 순수 규칙(설계 153 §6.4) - 에디터 메뉴와 분리해 EditMode로 검증한다.
    /// </summary>
    public static class UnitPartsImportRules
    {
        /// <summary>공용 대기 동작을 종류별 길이로 늘이거나 줄인다(기획 152 §4.2 - 숨쉬기 빠르기 유지). 키 시각에 같은 비율을 곱한다.</summary>
        public static float[] ScaleKeys(float[] times, float length, float targetLength)
        {
            var ratio = length > 0f ? targetLength / length : 1f;
            var scaled = new float[times.Length];
            for (var i = 0; i < times.Length; i++) scaled[i] = times[i] * ratio;
            return scaled;
        }

        /// <summary>
        /// 파츠 공격 클립 타이밍이 같은 종류 프레임 공격과 다르면 설명, 같으면 null(설계 153 §3.3) - 그림 방식을 바꿔도 판정이 바뀌지 않게.
        /// 프레임 공격이 없는 종류(새 유닛)는 비교하지 않는다.
        /// </summary>
        public static string TimingMismatch(string kind, UnitAttackTiming frame, float hit, float length)
        {
            if (frame.Duration <= 0f) return null;
            return UnitAttackTimingReader.Describe($"{kind} 파츠 공격", frame, new UnitAttackTiming(hit, length));
        }
    }
}
