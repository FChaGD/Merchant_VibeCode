using System;
using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>
    /// 시나리오 이동 테이블 검사(설계 138 §3). 오류를 모아 한 번에 던진다 - 하나 고치고 다시 임포트하는 왕복을 줄이기 위해서다.
    /// 직접 도로를 요구하는 이유: '이동' 창은 두 지점과 그 사이 도로 하나만 그린다(§4.2). 경로가 여러 구간이면 창과 실제 이동이 어긋난다.
    /// </summary>
    public static class ScenarioMoveTableValidator
    {
        public static void Validate(IReadOnlyList<ScenarioMoveRow> rows, ISet<int> cityIds, ISet<(int, int)> directRoads)
        {
            var errors = new List<string>();
            var ids = new HashSet<int>();
            foreach (var row in rows)
            {
                var at = $"ScenarioMove Id {row.Id}";
                if (!ids.Add(row.Id)) errors.Add($"{at}: Id 중복");
                if (!cityIds.Contains(row.FromCityId)) errors.Add($"{at}: 출발 도시 {row.FromCityId}가 City 테이블에 없다");
                if (!cityIds.Contains(row.ToCityId)) errors.Add($"{at}: 도착 도시 {row.ToCityId}가 City 테이블에 없다");
                if (!directRoads.Contains((row.FromCityId, row.ToCityId)) && !directRoads.Contains((row.ToCityId, row.FromCityId)))
                    errors.Add($"{at}: 도시 {row.FromCityId}–{row.ToCityId} 사이에 직접 도로가 없다");
                if (!ScenarioMoveIconKeys.IsValid(row.FromIcon)) errors.Add($"{at}: 알 수 없는 아이콘 키 '{row.FromIcon}'");
                if (!ScenarioMoveIconKeys.IsValid(row.ToIcon)) errors.Add($"{at}: 알 수 없는 아이콘 키 '{row.ToIcon}'");
                if (row.DurationSeconds < 0f) errors.Add($"{at}: 이동 시간은 0보다 커야 한다(빈칸 = 일반 계산)");
            }
            if (errors.Count > 0) throw new FormatException(string.Join("\n", errors));
        }
    }
}
