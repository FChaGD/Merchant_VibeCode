using Game.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core.Editor
{
    /// <summary>
    /// Field 씬의 모든 글자 버튼에 버튼 프레임(기획 117번)을 입힌다(사용자 지시 2026-11-23) - Field 버튼은 6개 넘는 빌더(이동 뷰·결과 팝업·대화·
    /// 이벤트·화물 회수·정비창·방향성 지시)가 만들어 Id를 나열하는 대신 씬 범위 일괄 적용을 쓴다. 따라서 모든 빌드가 끝난 뒤 마지막에 돌아야 한다.
    /// </summary>
    internal static class FieldArtSkinBuilder
    {
        public static void Apply(SceneUIRoot sceneUIRoot, Transform contentRoot)
        {
            var count = UIArtSkin.ApplyButtonFramesUnder(contentRoot);

            // 이동 뷰 상시 버튼(정비창·방향성 지시)은 Hub와 같이 한 줄 고정 - 안쪽 여백 때문에 두 줄로 꺾이지 않게.
            foreach (var id in new[] { FieldUIElementIds.FormationButton, FieldUIElementIds.TacticsButton })
            {
                var marker = EditorUIBuilder.FindMarker(sceneUIRoot, id);
                if (marker == null) Debug.LogWarning($"Field 아트 적용: '{id}' 요소를 찾을 수 없다.");
                else UIArtSkin.ApplyButtonFrame(marker.GetComponent<Image>(), singleLine: true);
            }

            Debug.Log($"Field 아트 적용: 글자 버튼 {count}개에 버튼 프레임 적용.");
        }
    }
}
