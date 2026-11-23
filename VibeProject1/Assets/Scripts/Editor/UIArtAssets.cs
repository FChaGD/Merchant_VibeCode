using UnityEditor;
using UnityEngine;

namespace Game.Core.Editor
{
    /// <summary>
    /// AI 생성 UI 아트(기획 117번) 경로·9-slice 테두리의 단일 출처. 인스톨러는 씬에 스프라이트 참조를 직렬화하므로
    /// 런타임 Resources.Load는 쓰지 않는다 - Resources 폴더는 기획 117번 §6 저장 규격(사용자 지정)을 따른 것.
    /// </summary>
    internal static class UIArtAssets
    {
        public const string IconsFolder = "Assets/Resources/UI/Icons";
        public const string FramesFolder = "Assets/Resources/UI/Frames";

        public const string GoldIcon = "Gold";
        public const string WagonIcon = "Wagon";
        public const string MercenaryFacilityIcon = "MercenaryFacility";
        public const string ReputationIcon = "Reputation";
        public const string PanelFrame = "PanelFrame";
        public const string ButtonFrame = "ButtonFrame";

        // 양피지 바탕 위 글자색 - 흰 글자·밝은 경고색은 밝은 바탕에서 읽히지 않는다. 경고 두 색은 기획 82번 D4의 노랑·빨강 의미를 유지한 어두운 변형.
        public static readonly Color TextOnParchment = new(0.24f, 0.15f, 0.08f, 1f);
        public static readonly Color WarningOnParchment = new(0.72f, 0.45f, 0f, 1f);
        public static readonly Color DangerOnParchment = new(0.72f, 0.1f, 0.08f, 1f);

        // 테두리(좌·하·우·상, 저장본 픽셀). PanelFrame은 모서리 가죽 조각, ButtonFrame은 둥근 모서리를 덮는 폭.
        public static Vector4 FrameBorder(string frameName) => frameName switch
        {
            PanelFrame => new Vector4(36f, 36f, 36f, 36f),
            ButtonFrame => new Vector4(44f, 44f, 44f, 44f),
            _ => Vector4.zero,
        };

        public static Sprite LoadIcon(string name) => Load($"{IconsFolder}/{name}.png");
        public static Sprite LoadFrame(string name) => Load($"{FramesFolder}/{name}.png");

        private static Sprite Load(string path)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) Debug.LogWarning($"UI 아트 스프라이트를 찾을 수 없다: {path} (스프라이트 임포트 여부 확인)");
            return sprite;
        }
    }
}
