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
        public static ISceneLoadingTask Create(Func<BattleBackgroundGridView> floorView)
        {
            var steps = new List<Action>();
            for (var i = 0; i < BattleCloudLibrary.Count; i++)
            {
                var index = i;
                steps.Add(() => BattleCloudLibrary.Texture(index));
            }
            steps.Add(() =>
            {
                var view = floorView();
                if (view != null) view.Prewarm();
            });
            return new SteppedSceneLoadingTask("전투 화면 준비 중", steps);
        }
    }
}
