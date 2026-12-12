using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core.Editor
{
    /// <summary>오류 화면(설계 149 §3.6)을 Bootstrap에 get-or-create로 조립한다. 씬 전환 커튼(100)보다 위라 전환·장막 중에도 보인다.</summary>
    internal static class FatalErrorUIBuilder
    {
        private const int SortingOrder = 200;

        public static FatalErrorView Build(Transform managersRoot)
        {
            var canvas = EditorUIBuilder.GetOrCreateManager<Canvas>(managersRoot, "FatalErrorCanvas");
            canvas.gameObject.layer = LayerMask.NameToLayer("UI");
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            var scaler = EditorUIBuilder.GetOrAddComponent<CanvasScaler>(canvas.gameObject);
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = 1f;
            EditorUIBuilder.GetOrAddComponent<GraphicRaycaster>(canvas.gameObject);

            var root = EditorUIBuilder.GetOrCreateUIObject(canvas.transform, "FatalError");
            EditorUIBuilder.SetStretch(root.GetComponent<RectTransform>());
            EditorUIBuilder.EnsureImage(root, new Color(0.08f, 0.04f, 0.04f, 1f)).raycastTarget = true; // 뒤 화면 클릭 차단

            EditorUIBuilder.EnsureTextBlock(root.transform, "Title", new Vector2(0.1f, 0.82f), new Vector2(0.9f, 0.92f), 34f, TextAlignmentOptions.Center, Color.white).text = "오류로 게임을 계속할 수 없습니다";
            var code = EditorUIBuilder.EnsureTextBlock(root.transform, "Code", new Vector2(0.1f, 0.73f), new Vector2(0.9f, 0.81f), 26f, TextAlignmentOptions.Center, new Color(1f, 0.65f, 0.45f, 1f));
            var message = EditorUIBuilder.EnsureTextBlock(root.transform, "Message", new Vector2(0.12f, 0.25f), new Vector2(0.88f, 0.71f), 22f, TextAlignmentOptions.TopLeft, Color.white);
            message.richText = false; // 예외 문구의 <>가 태그로 읽혀 사라지지 않게

            var quitGo = EditorUIBuilder.GetOrCreateUIObject(root.transform, "Quit");
            EditorUIBuilder.SetAnchors(quitGo.GetComponent<RectTransform>(), new Vector2(0.4f, 0.1f), new Vector2(0.6f, 0.19f));
            var image = EditorUIBuilder.EnsureImage(quitGo, Color.white);
            var quit = EditorUIBuilder.EnsureButton(quitGo);
            EditorUIBuilder.EnsureLabel(quitGo.transform, "종료", autoSize: true, minFontSize: 14f, maxFontSize: 26f);
            UIArtSkin.ApplyButtonFrame(image, singleLine: true);

            // 뷰는 화면이 꺼져 있어도 요청을 받아야 해 캔버스에 붙인다.
            var view = EditorUIBuilder.GetOrAddComponent<FatalErrorView>(canvas.gameObject);
            var so = new SerializedObject(view);
            so.FindProperty("root").objectReferenceValue = root;
            so.FindProperty("codeText").objectReferenceValue = code;
            so.FindProperty("messageText").objectReferenceValue = message;
            so.FindProperty("quitButton").objectReferenceValue = quit;
            so.ApplyModifiedProperties();
            root.SetActive(false);
            return view;
        }
    }
}
