using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.Core
{
    /// <summary>
    /// 해금 테이블 검사(설계 137 §5.2). 코드 상수(UnlockKeys)와 테이블이 1:1이어야 한다 - 한쪽에만 있는 키는 화면이 영영 잠기거나 테이블이 아무것도 열지 못하는
    /// 조용한 오류가 되기 때문이다. 오류를 모아 한 번에 던진다(QuestTableValidator와 같은 방식).
    /// </summary>
    public static class UnlockTableValidator
    {
        /// <summary>Highlight 칸 - Y 또는 빈칸만. 다른 표기를 조용히 "강조 없음"으로 읽지 않는다.</summary>
        public static bool ParseHighlight(string text, int id) => (text ?? "").Trim() switch
        {
            "" => false,
            "Y" => true,
            var other => throw new FormatException($"Unlock Id {id}: Highlight '{other}'는 Y 또는 빈칸이어야 한다."),
        };

        public static void Validate(IReadOnlyList<UnlockRow> rows)
        {
            var errors = new List<string>();
            var ids = new HashSet<int>();
            var keys = new HashSet<string>();
            var registry = EncounterConditionRegistry.CreateDefault();

            foreach (var row in rows)
            {
                if (!ids.Add(row.Id)) errors.Add($"Id {row.Id}가 중복됐다.");
                if (string.IsNullOrWhiteSpace(row.Key))
                {
                    errors.Add($"Id {row.Id}: Key가 비어 있다.");
                    continue;
                }
                if (!keys.Add(row.Key)) errors.Add($"Key '{row.Key}'가 중복됐다.");
                if (!UnlockKeys.All.Contains(row.Key)) errors.Add($"Key '{row.Key}'는 코드(UnlockKeys)에 없다.");
                if (!string.IsNullOrWhiteSpace(row.Panel) && !UnlockKeys.IsKnownPanel(row.Panel)) errors.Add($"Key '{row.Key}': 알 수 없는 패널 '{row.Panel}'.");
                if (row.Highlight && !UnlockKeys.IsFacility(row.Key)) errors.Add($"Key '{row.Key}': Highlight는 시설 행에만 쓴다.");
                EncounterConditionTextRules.CheckWithoutPlace($"Key '{row.Key}'", row.Condition, registry, errors);
            }

            foreach (var key in UnlockKeys.All)
            {
                if (!keys.Contains(key)) errors.Add($"코드 키 '{key}'가 테이블에 없다.");
            }

            if (errors.Count > 0) throw new FormatException("Unlock 테이블 오류:\n" + string.Join("\n", errors));
        }
    }
}
