using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 공격 클립 Hit Event의 수신자(설계 126 §5.3). Animator는 클립 Event마다 같은 GameObject 컴포넌트에서 같은 이름의 메서드를 찾고,
    /// 없으면 실행 중 오류를 남긴다. 피해는 시뮬레이션이 Event 시각을 값으로 읽어 처리하므로(§5.4) 여기서는 아무것도 하지 않는다 -
    /// 공격 방향·투사체 설계(127·128)가 표시용 반응을 붙일 자리다.
    /// </summary>
    public class UnitAnimationEventReceiver : MonoBehaviour
    {
        public void Hit() { }
    }
}
