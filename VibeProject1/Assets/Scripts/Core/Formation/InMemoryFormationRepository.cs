using System;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 배치 UI에서 적용한 FormationLayout을 현재 플레이 세션 동안 보관한다. 상행 종료나 앱 재시작과
    /// 함께 사라지는 인메모리 저장소다 - "게임 세이브"가 아니라 "현재 상행에 적용"이라는 개념에 맞춘 것이다.
    /// </summary>
    public class InMemoryFormationRepository : MonoBehaviour, IFormationRepository, INewGameReset, IManagedComponent
    {
        private FormationLayout appliedLayout;

        public event Action Changed;

        public void RegisterSelf(IDependencyRegistrar registrar)
        {
            registrar.Register<IFormationRepository>(this);
        }

        public void ResolveDependencies(IDependencyResolver registrar)
        {
            // 다른 매니저에 대한 의존성이 없다.
        }

        // 새 게임(설계 141 §4.2) - 적용된 편성 없음(빈 로스터의 배치가 남지 않게).
        public int NewGameResetOrder => NewGameResetOrders.Default;

        public void ResetForNewGame()
        {
            appliedLayout = null;
            Changed?.Invoke();
        }

        public bool TryLoadCurrent(out FormationLayout layout)
        {
            layout = appliedLayout;
            return appliedLayout != null;
        }

        public void Apply(FormationLayout layout)
        {
            appliedLayout = layout;
            Changed?.Invoke();
        }
    }
}
