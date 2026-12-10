using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 캐릭터 HP 회복 계산(설계 147 §5, 기획 146). 계기 수신·기록은 CharacterRecoveryManager가 하고 여기는 값만 계산한다 - 주점·지원가 회복이
    /// 더해져도 계산은 이 클래스에 모은다. 회복은 HP를 깎지 않는다(숙소 회복으로 상한을 넘은 상태에서 자가 회복 신호가 와도 그대로).
    /// </summary>
    public static class HpRecoveryRules
    {
        /// <summary>자가 회복 상한 = 전투 전 HP − 피해 × (1 − n/100). 피해가 없으면 false - 이전 상한을 유지해야 한다(기획 146 §3.3).</summary>
        public static bool TryComputeCap(float hpBefore, float hpAfter, float ratePercent, out float cap)
        {
            var damage = hpBefore - hpAfter;
            if (damage <= 0f)
            {
                cap = 0f;
                return false;
            }
            cap = hpBefore - damage * (1f - Mathf.Clamp(ratePercent, 0f, 100f) / 100f);
            return true;
        }

        /// <summary>자가 회복 1회. 상한 이상이면 그대로.</summary>
        public static float Step(float current, float cap, float amount)
            => current >= cap ? current : Mathf.Min(current + amount, cap);

        /// <summary>숙소 하루 회복 - 최대 HP 비율만큼, 최대 HP까지. 자가 회복 상한과 무관(기획 146 §3.2).</summary>
        public static float InnRecovered(float current, float maxHp, float ratio)
            => Mathf.Min(current + maxHp * ratio, maxHp);
    }
}
