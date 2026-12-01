using Game.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core.Editor
{
    /// <summary>
    /// Field 씬에 UI 아트(기획 117·118번)를 입힌다 - 모든 빌드가 끝난 뒤 마지막에 돌아 구조 빌더가 넣은 단색 배경·글자색을 덮어쓴다.
    /// 버튼은 6개 넘는 빌더가 만들어 씬 범위 일괄 적용, 그 밖의 요소는 Field 전용(이동 화면·결과 팝업·전투 바닥)만 여기서 나열하고
    /// Hub와 공용인 패널은 SharedPanelArtSkin에 맡긴다.
    /// </summary>
    internal static class FieldArtSkinBuilder
    {
        private const float GaugeBorderScale = 1.5f;
        private const float BannerBorderScale = 1.2f;
        private const float LargePanelBorderScale = 2f;
        // 게이지 채움이 가죽 틀 안쪽 홈에만 보이도록 들이는 여백(px) - 틀 테두리(24/16px ÷ 1.5)와 맞춘다.
        private static readonly Vector2 GaugeFillInset = new(14f, 8f);
        // 붉은 경고 띠 위 글자 - 검정은 진한 빨강 위에서 읽히지 않는다.
        private static readonly Color TextOnRedBanner = new(1f, 0.95f, 0.85f, 1f);

        public static void Apply(SceneUIRoot sceneUIRoot, Transform contentRoot)
        {
            // 기호 아이콘(설계 134 §4)은 맨 앞 - 아래 버튼 일괄 프레임 적용이 아이콘 버튼을 건너뛰게 하려면 먼저 바꿔 둬야 한다.
            SymbolIconArtSkin.Apply(sceneUIRoot);

            var count = UIArtSkin.ApplyButtonFramesUnder(contentRoot);

            // 이동 화면 상시 버튼(정비창·방향성 지시)은 Hub와 같이 한 줄 고정 - 안쪽 여백 때문에 두 줄로 꺾이지 않게.
            foreach (var id in new[] { FieldUIElementIds.FormationButton, FieldUIElementIds.TacticsButton })
            {
                var marker = EditorUIBuilder.FindMarker(sceneUIRoot, id);
                if (marker == null) Debug.LogWarning($"Field 아트 적용: '{id}' 요소를 찾을 수 없다.");
                else UIArtSkin.ApplyButtonFrame(marker.GetComponent<Image>(), singleLine: true);
            }

            ApplyMovementView(sceneUIRoot);

            var resultPanel = contentRoot.Find("ResultPopup/Panel")?.GetComponent<Image>();
            UIArtSkin.ApplySlicedFrame(resultPanel, UIArtAssets.LargePanelFrame, LargePanelBorderScale);
            UIArtSkin.RecolorOwnTexts(resultPanel, UIArtAssets.TextOnParchment);

            SharedPanelArtSkin.Apply(sceneUIRoot);
            ApplyBattleFloor();

            Debug.Log($"Field 아트 적용: 글자 버튼 {count}개에 버튼 프레임 적용.");
        }

        private static void ApplyMovementView(SceneUIRoot sceneUIRoot)
        {
            var gauge = EditorUIBuilder.FindMarker(sceneUIRoot, FieldUIElementIds.ProgressGauge);
            if (gauge != null)
            {
                UIArtSkin.ApplySlicedFrame(gauge.GetComponent<Image>(), UIArtAssets.GaugeFrame, GaugeBorderScale);
                var fill = gauge.transform.Find("Fill") as RectTransform;
                if (fill != null)
                {
                    UIArtSkin.ApplyFillSprite(fill.GetComponent<Image>(), UIArtAssets.GaugeFill);
                    fill.offsetMin = GaugeFillInset;
                    fill.offsetMax = -GaugeFillInset;
                }
            }

            var notice = EditorUIBuilder.FindMarker(sceneUIRoot, FieldUIElementIds.LegArrivalNotice)?.GetComponent<Image>();
            UIArtSkin.ApplySlicedFrame(notice, UIArtAssets.NoticeBanner, BannerBorderScale);
            UIArtSkin.RecolorOwnTexts(notice, UIArtAssets.TextOnParchment);

            var warning = EditorUIBuilder.FindMarker(sceneUIRoot, FieldUIElementIds.EncounterWarning)?.GetComponent<Image>();
            UIArtSkin.ApplySlicedFrame(warning, UIArtAssets.WarningBanner, BannerBorderScale);
            UIArtSkin.RecolorOwnTexts(warning, TextOnRedBanner);

            var movementView = EditorUIBuilder.FindMarker(sceneUIRoot, FieldUIElementIds.MovementViewRoot);
            if (movementView == null) return;
            SharedPanelArtSkin.SmallPanel(movementView.transform, "ManualTalk/MemberList");
            SharedPanelArtSkin.ApplyBubble(movementView.transform, "DialogueView/Body/Bubble");
            UIArtSkin.ApplyFillSprite(movementView.transform.Find("DialogueView/Body/TimerBar")?.GetComponent<Image>(), UIArtAssets.GaugeFill);
        }

        // 전투 바닥은 Bootstrap의 배치 맵으로 깐다(Docs/설계/121번) - 여기서는 맵이 없을 때 깔 단일 그림(잔디)과 바닥 머티리얼만 뷰의 직렬화 필드로 넘긴다.
        private static void ApplyBattleFloor()
        {
            var view = EditorBattleWorldBuilder.EnsureBattleWorldRoot().GetComponent<BattleBackgroundGridView>();
            if (view == null) return;
            var so = new SerializedObject(view);
            so.FindProperty("tileSprite").objectReferenceValue = EditorBattleFloorSetBuilder.LoadFallbackSprite();
            so.FindProperty("floorMaterial").objectReferenceValue = EditorBattleFloorSetBuilder.EnsureMaterial();
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
