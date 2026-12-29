using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core.Editor
{
    /// <summary>로딩 화면(검은 커튼 + 로딩바) 조립. Bootstrap과 배틀 테스트 씬 인스톨러가 같은 화면을 쓴다.</summary>
    internal static class EditorLoadingScreenBuilder
    {
        // Hub↔Field 씬 전환 연출용 커튼은 Bootstrap(영속) 스코프여야 한다 - 콘텐츠 씬 스코프 오브젝트는
        // 그 씬이 언로드되는 순간 함께 파괴되기 때문이다(Docs/설계/10-2026-08-26-씬전환_연출_아키텍처.md §5).
        // 스케일 모드는 Hub.unity/Field.unity 실측(uiScaleMode=0=ConstantPixelSize, scaleFactor=1)과
        // 반드시 일치해야 한다(2026-09-08 실전 확인 - Docs/Refactor/2026-09-08_Hub.md §2-3/§3 수정 K 정정).
        // ScaleWithScreenSize + referenceResolution 값을 콘텐츠 씬과 맞추는 걸로는 부족하다 -
        // SceneTransitionEffectController.PlayTransition이 contentRoot.rect.width(콘텐츠 캔버스의 1:1
        // 픽셀 단위 값)를 커튼의 anchoredPosition에 그대로 대입하는데, 커튼이 ScaleWithScreenSize라면
        // 그 값이 커튼 자신의 scaleFactor로 다시 배율되어(예: 1920x1080 화면에서 referenceResolution
        // 800x600이면 2.4배) 슬라이드 시작/도착 타이밍이 어긋나 커튼과 콘텐츠 사이에 빈 화면이 보이는
        // 회귀가 있었다(실전 확인). ConstantPixelSize로 맞추면 두 캔버스가 항상 "1 unit = 1 픽셀"로
        // 일치해 이 문제가 해상도와 무관하게 근본적으로 사라진다.
        public static (SceneTransitionCurtainView curtain, SceneLoadingBarView loadingBar) Build(Transform managersRoot)
        {
            var canvas = EditorUIBuilder.GetOrCreateManager<Canvas>(managersRoot, "SceneTransitionCanvas");
            canvas.gameObject.layer = LayerMask.NameToLayer("UI");
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100; // Hub/Field 콘텐츠 씬 캔버스보다 항상 위에 그려지도록 충분히 높은 값

            var scaler = EditorUIBuilder.GetOrAddComponent<CanvasScaler>(canvas.gameObject);
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = 1f;

            EditorUIBuilder.GetOrAddComponent<GraphicRaycaster>(canvas.gameObject);

            var curtainGo = EditorUIBuilder.GetOrCreateUIObject(canvas.transform, "Curtain");
            EditorUIBuilder.SetStretch(curtainGo.GetComponent<RectTransform>());
            EditorUIBuilder.EnsureImage(curtainGo, Color.black);
            var canvasGroup = EditorUIBuilder.GetOrAddComponent<CanvasGroup>(curtainGo);
            var curtainView = EditorUIBuilder.GetOrAddComponent<SceneTransitionCurtainView>(curtainGo);
            curtainGo.SetActive(false); // 평상시엔 숨김 - 로딩을 시작하는 쪽이 Show()로 켠다

            var curtainSerialized = new SerializedObject(curtainView);
            curtainSerialized.FindProperty("canvasGroup").objectReferenceValue = canvasGroup;
            curtainSerialized.ApplyModifiedProperties();

            var loadingBar = BuildLoadingBar(curtainGo.transform);

            return (curtainView, loadingBar);
        }

        // 커튼 위 로딩바(Docs/설계/67번 §4.7): "로딩 중" 문구 + 게이지 + 현재 작업 이름 + 백분율. 커튼의 자식이라 커튼과 함께 켜지고,
        // 평상시엔 숨김 - 연출 컨트롤러가 로딩 중에만 보인다.
        private static SceneLoadingBarView BuildLoadingBar(Transform curtain)
        {
            var bar = EditorUIBuilder.GetOrCreateUIObject(curtain, "LoadingBar");
            EditorUIBuilder.SetAnchors(bar.GetComponent<RectTransform>(), new Vector2(0.3f, 0.1f), new Vector2(0.7f, 0.24f));

            var title = EditorUIBuilder.GetOrCreateUIObject(bar.transform, "Title");
            EditorUIBuilder.SetAnchors(title.GetComponent<RectTransform>(), new Vector2(0f, 0.66f), Vector2.one);
            EditorUIBuilder.EnsureLabel(title.transform, "로딩 중", autoSize: true, minFontSize: 14f, maxFontSize: 28f).color = Color.white;

            var gauge = EditorUIBuilder.GetOrCreateUIObject(bar.transform, "Gauge");
            EditorUIBuilder.SetAnchors(gauge.GetComponent<RectTransform>(), new Vector2(0f, 0.4f), new Vector2(1f, 0.58f));
            var gaugeImage = EditorUIBuilder.EnsureImage(gauge, new Color(0.25f, 0.25f, 0.25f, 1f));
            gaugeImage.raycastTarget = false;
            // 채움은 채움 영역 안에 둔다 - 게이지 아트의 안쪽 여백(설계 132 §2).
            var fillArea = EditorUIBuilder.EnsureGaugeFillArea(gauge.transform);
            var fill = EditorUIBuilder.GetOrCreateUIObject(fillArea, "Fill");
            var fillRect = fill.GetComponent<RectTransform>();
            EditorUIBuilder.SetAnchors(fillRect, Vector2.zero, new Vector2(0f, 1f));
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            var fillImage = EditorUIBuilder.EnsureImage(fill, new Color(0.9f, 0.8f, 0.45f, 1f));
            fillImage.raycastTarget = false;
            // 게이지 아트(기획 131) - 단색을 덮어쓴다.
            UIArtSkin.ApplyAnchoredGauge(gaugeImage, fillArea, fillImage);

            var step = EditorUIBuilder.GetOrCreateUIObject(bar.transform, "Step");
            EditorUIBuilder.SetAnchors(step.GetComponent<RectTransform>(), Vector2.zero, new Vector2(0.8f, 0.34f));
            var stepLabel = EditorUIBuilder.EnsureLabel(step.transform, string.Empty, autoSize: true, minFontSize: 12f, maxFontSize: 20f);
            stepLabel.alignment = TextAlignmentOptions.MidlineLeft;
            stepLabel.color = Color.white;

            var percent = EditorUIBuilder.GetOrCreateUIObject(bar.transform, "Percent");
            EditorUIBuilder.SetAnchors(percent.GetComponent<RectTransform>(), new Vector2(0.8f, 0f), new Vector2(1f, 0.34f));
            var percentLabel = EditorUIBuilder.EnsureLabel(percent.transform, string.Empty, autoSize: true, minFontSize: 12f, maxFontSize: 20f);
            percentLabel.alignment = TextAlignmentOptions.MidlineRight;
            percentLabel.color = Color.white;

            var view = EditorUIBuilder.GetOrAddComponent<SceneLoadingBarView>(bar);
            var so = new SerializedObject(view);
            so.FindProperty("fill").objectReferenceValue = fillRect;
            so.FindProperty("stepLabel").objectReferenceValue = stepLabel;
            so.FindProperty("percentLabel").objectReferenceValue = percentLabel;
            so.ApplyModifiedProperties();

            bar.SetActive(false);
            return view;
        }
    }
}
