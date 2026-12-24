using System;
using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>장소 없이 판정하는 표(해금·정보/지식 탭)의 조건 열 검사. 항상 거짓이 되는 조건과 형식 오류를 임포트에서 막는다.</summary>
    public static class EncounterConditionTextRules
    {
        public static void CheckWithoutPlace(string owner, string condition, EncounterConditionRegistry registry, List<string> errors)
        {
            if (string.IsNullOrWhiteSpace(condition)) return;
            try
            {
                foreach (var c in EncounterConditionParser.Parse(condition))
                {
                    if (!EncounterConditionKeys.IsAllowedWithoutPlace(c.Key)) errors.Add($"{owner}: 조건 '{c.Key}'는 장소가 없어 쓸 수 없다(항상 거짓).");
                    if (!registry.IsValidArgument(c.Key, c.Argument)) errors.Add($"{owner}: 조건 '{c.Key}:{c.Argument}'의 값이 형식에 맞지 않는다.");
                }
            }
            catch (FormatException e)
            {
                errors.Add($"{owner}: {e.Message}");
            }
        }
    }
}
