using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core.Editor
{
    /// <summary>
    /// 인물 등장 연출 화면(설계 140 §6)을 ContentRoot 아래 이벤트 화면 바로 뒤 형제로 get-or-create 조립한다 - 이벤트·대화 화면 위에 그린다.
    /// 불투명 배경이 같은 캔버스의 다른 UI를 가리고 클릭을 받는다. 상체 확대는 흑백·단색 혼합 머티리얼(Game/UI/GrayTint)을 쓴다. 루트는 비활성으로 저장한다.
    /// </summary>
    internal static class FieldIntroUIBuilder
    {
        public const string MaterialPath = "Assets/Materials/IntroGrayTint.mat";
        private const string ShaderName = "Game/UI/GrayTint";

        public static Transform Build(Transform parent, Transform placeAfter)
        {
            var host = EditorUIBuilder.GetOrCreateUIObject(parent, "CharacterIntro");
            EditorUIBuilder.SetStretch(host.GetComponent<RectTransform>());
            EditorUIBuilder.EnsureMarker(host, FieldUIElementIds.CharacterIntro);
            if (placeAfter != null) EditorUIBuilder.PlaceSiblingAfter(host.transform, placeAfter);

            var root = EditorUIBuilder.GetOrCreateUIObject(host.transform, "Body");
            EditorUIBuilder.SetStretch(root.GetComponent<RectTransform>());
            EditorUIBuilder.EnsureImage(root, new Color(0.03f, 0.03f, 0.04f, 1f)).raycastTarget = true;
            var catcher = EditorUIBuilder.GetOrAddComponent<FieldDialogueClickCatcher>(root);

            // 상체 확대: 위쪽 띠 x -.05~1.05(좌우 미끄러짐 여유), y .40~.95 - 전신 그림보다 먼저 만들어 뒤에 그린다.
            var cropGo = EditorUIBuilder.GetOrCreateUIObject(root.transform, "Crop");
            EditorUIBuilder.SetAnchors(cropGo.GetComponent<RectTransform>(), new Vector2(-0.05f, 0.40f), new Vector2(1.05f, 0.95f));
            var crop = EditorUIBuilder.GetOrAddComponent<RawImage>(cropGo);
            crop.raycastTarget = false;
            crop.material = GetOrCreateMaterial();

            // 전신 그림: x .35~.65, y .02~.92 (오른쪽에서 중앙으로 들어온다)
            var figureGo = EditorUIBuilder.GetOrCreateUIObject(root.transform, "Figure");
            EditorUIBuilder.SetAnchors(figureGo.GetComponent<RectTransform>(), new Vector2(0.35f, 0.02f), new Vector2(0.65f, 0.92f));
            var figure = EditorUIBuilder.EnsureImage(figureGo, Color.white);
            figure.raycastTarget = false;

            // 이름: 왼쪽 아래 x .04~.40, y .06~.22 - 워드아트 그림 또는 글자
            var nameGo = EditorUIBuilder.GetOrCreateUIObject(root.transform, "Name");
            EditorUIBuilder.SetAnchors(nameGo.GetComponent<RectTransform>(), new Vector2(0.04f, 0.06f), new Vector2(0.40f, 0.22f));
            var nameGroup = EditorUIBuilder.GetOrAddComponent<CanvasGroup>(nameGo);
            nameGroup.blocksRaycasts = false;
            var artGo = EditorUIBuilder.GetOrCreateUIObject(nameGo.transform, "Art");
            EditorUIBuilder.SetStretch(artGo.GetComponent<RectTransform>());
            var art = EditorUIBuilder.EnsureImage(artGo, Color.white);
            art.raycastTarget = false;
            art.preserveAspect = true;
            var text = EditorUIBuilder.EnsureTextBlock(nameGo.transform, "Text", Vector2.zero, Vector2.one, 54f, TextAlignmentOptions.Left, new Color(1f, 0.92f, 0.7f));
            text.fontStyle = FontStyles.Bold;

            var view = EditorUIBuilder.GetOrAddComponent<CharacterIntroView>(host);
            var so = new SerializedObject(view);
            so.FindProperty("root").objectReferenceValue = root;
            so.FindProperty("clickCatcher").objectReferenceValue = catcher;
            so.FindProperty("figureRect").objectReferenceValue = figureGo.GetComponent<RectTransform>();
            so.FindProperty("figure").objectReferenceValue = figure;
            so.FindProperty("cropRect").objectReferenceValue = cropGo.GetComponent<RectTransform>();
            so.FindProperty("crop").objectReferenceValue = crop;
            so.FindProperty("nameArt").objectReferenceValue = art;
            so.FindProperty("nameText").objectReferenceValue = text;
            so.FindProperty("nameGroup").objectReferenceValue = nameGroup;
            so.FindProperty("portraits").objectReferenceValue = EditorDialogueBuilder.GetOrCreatePortraitCatalog();
            so.ApplyModifiedProperties();

            root.SetActive(false);
            return host.transform;
        }

        private static Material GetOrCreateMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material != null) return material;
            var shader = Shader.Find(ShaderName);
            if (shader == null)
            {
                Debug.LogWarning($"셰이더 '{ShaderName}'를 찾을 수 없다 - 상체 확대가 필터 없이 그려진다.");
                return null;
            }
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, MaterialPath);
            AssetDatabase.SaveAssets();
            return material;
        }
    }
}
