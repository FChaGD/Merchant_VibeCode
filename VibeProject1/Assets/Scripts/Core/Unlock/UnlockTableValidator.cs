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
                CheckCondition(row, registry, errors);
            }

            foreach (var key in UnlockKeys.All)
            {
                if (!keys.Contains(key)) errors.Add($"코드 키 '{key}'가 테이블에 없다.");
            }

            if (errors.Count > 0) throw new FormatException("Unlock 테이블 오류:\n" + string.Join("\n", errors));
        }

        private static void CheckCondition(UnlockRow row, EncounterConditionRegistry registry, List<string> errors)
        {
            if (string.IsNullOrWhiteSpace(row.Condition)) return;
            try
            {
                foreach (var c in EncounterConditionParser.Parse(row.Condition))
                {
                    if (!EncounterConditionKeys.IsAllowedWithoutPlace(c.Key)) errors.Add($"Key '{row.Key}': 조건 '{c.Key}'는 해금 조건으로 쓸 수 없다(항상 거짓).");
                    if (!registry.IsValidArgument(c.Key, c.Argument)) errors.Add($"Key '{row.Key}': 조건 '{c.Key}:{c.Argument}'의 값이 형식에 맞지 않는다.");
                }
            }
            catch (FormatException e)
            {
                errors.Add($"Key '{row.Key}': {e.Message}");
            }
        }
    }
}
