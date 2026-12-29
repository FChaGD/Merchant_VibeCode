using System;
using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>
    /// 첫 전투 시작 때 끊기지 않게 전투 화면을 미리 준비하는 로딩 작업(Docs/설계/170번). Field와 배틀 테스트가 같은 작업을 써야
    /// 배틀 테스트에서 본 결과를 Field에서도 믿을 수 있다.
    /// </summary>
    internal static class BattleViewLoadingTask
    {
        /// <param name="floorView">실행 시점의 바닥 뷰 - 작업은 초기화 때 한 번 등록되고 Field의 뷰는 상행마다 바뀐다.</param>
        /// <param name="unitViewSteps">유닛 그림 준비 단계. 나올 유닛을 미리 알 수 없는 배틀 테스트는 넘기지 않는다.</param>
        public static ISceneLoadingTask Create(Func<BattleBackgroundGridView> floorView, Func<IEnumerable<Action>> unitViewSteps = null)
            => new SteppedSceneLoadingTask("전투 화면 준비 중", Steps(floorView, unitViewSteps));

        private static IEnumerable<Action> Steps(Func<BattleBackgroundGridView> floorView, Func<IEnumerable<Action>> unitViewSteps)
        {
            for (var i = 0; i < BattleCloudLibrary.Count; i++)
            {
                var index = i;
                yield return () => BattleCloudLibrary.Texture(index);
            }
            yield return () =>
            {
                var view = floorView();
                if (view != null) view.Prewarm();
            };
            if (unitViewSteps == null) yield break;
            foreach (var step in unitViewSteps()) yield return step;
        }
    }
}
