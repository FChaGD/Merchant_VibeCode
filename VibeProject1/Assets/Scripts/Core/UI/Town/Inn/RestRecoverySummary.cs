using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 휴식 화면의 HP 회복 문구(기획 156 §6-12). 휴식을 시작할 때 다친 캐릭터의 HP를 적어 두고 현재 값과 나란히 보여 준다 - 하루 회복량만 보이면
    /// 며칠 쉰 결과를 알 수 없어서다. 멀쩡한 캐릭터는 변화가 없어 뺀다. HP 계산·기록은 CharacterRecoveryManager가 하고 여기서는 읽기만 한다.
    /// </summary>
    public sealed class RestRecoverySummary
    {
        public const string NoneHurt = "회복할 캐릭터 없음";

        private readonly IUnitConditionRepository conditions;
        private readonly Func<string, string> nameOf;
        private readonly int maxLines;
        private readonly List<(string Id, float Start)> hurt = new();

        public RestRecoverySummary(IUnitConditionRepository conditions, Func<string, string> nameOf, int maxLines)
        {
            this.conditions = conditions;
            this.nameOf = nameOf;
            this.maxLines = maxLines;
        }

        public void Begin()
        {
            hurt.Clear();
            if (conditions == null) return;
            foreach (var id in conditions.TrackedUnitIds)
            {
                var hp = conditions.GetCurrentHpOrMax(id);
                if (hp < conditions.GetMaxHp(id)) hurt.Add((id, hp));
            }
            // 자리가 모자라면 많이 다친 캐릭터부터 보이게.
            hurt.Sort((a, b) => (a.Start / conditions.GetMaxHp(a.Id)).CompareTo(b.Start / conditions.GetMaxHp(b.Id)));
        }

        public string Build()
        {
            if (conditions == null) return PlaceholderText.Missing;

            // 휴식 이벤트로 이탈한 캐릭터는 최대 HP를 알 수 없다(0) - 뺀다.
            var shown = hurt.FindAll(h => conditions.GetMaxHp(h.Id) > 0f);
            if (shown.Count == 0) return NoneHurt;

            var lines = shown.Count > maxLines ? maxLines - 1 : shown.Count;
            var text = new StringBuilder();
            for (var i = 0; i < lines; i++)
            {
                if (i > 0) text.Append('\n');
                var (id, start) = shown[i];
                text.Append(nameOf(id)).Append(" HP ").Append(Mathf.RoundToInt(start)).Append(" → ")
                    .Append(Mathf.RoundToInt(conditions.GetCurrentHpOrMax(id))).Append(" / ").Append(Mathf.RoundToInt(conditions.GetMaxHp(id)));
            }
            if (lines < shown.Count) text.Append("\n외 ").Append(shown.Count - lines).Append('명');
            return text.ToString();
        }
    }
}
