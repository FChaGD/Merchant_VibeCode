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

        // Field UI(기획 118번).
        public const string TexturesFolder = "Assets/Resources/UI/Textures";
        public const string LargePanelFrame = "LargePanelFrame";
        public const string SpeechBubble = "SpeechBubble";
        public const string GaugeFrame = "GaugeFrame";
        public const string GaugeFill = "GaugeFill";
        public const string NoticeBanner = "NoticeBanner";
        public const string WarningBanner = "WarningBanner";
        public const string ToggleBox = "ToggleBox";
        public const string FormationSlot = "FormationSlot";
        public const string SpeechTailIcon = "SpeechTail";
        public const string DropdownArrowIcon = "DropdownArrow";
        public const string CheckmarkIcon = "Checkmark";

        // 기획 133·설계 134 - 기호 아이콘(테두리 없는 아이콘 버튼), 상행 지도 표식·도로·바탕.
        public const string StepArrowIcon = "StepArrow"; // 아래를 가리킴 - 회전해서 ▲·< >에도 쓴다.
        public const string CloseIcon = "Close";
        public const string CityMarkerIcon = "CityMarker";
        public const string GateMarkerIcon = "GateMarker";
        public const string CurrentLocationIcon = "CurrentLocation";
        public const string UnknownPlaceIcon = "UnknownPlace";
        public const string MapRoad = "MapRoad";
        public const string MapParchment = "MapParchment";
        // 전투 바닥(Docs/설계/121번 §6) - 분류별 띠 {분류}_Array(2D Array 임포트)·경계 노이즈 FloorEdgeNoise·단일 그림용 Grass_1.
        // 낱장·DirtEdge는 셰이더 방식에서 쓰지 않아 삭제했다(원본은 ArtSource/BattleFloor). 예전 단일 바닥 그림(BattleFloorTile)도 쓰지 않는다.
        public const string BattleFloorFolder = TexturesFolder + "/BattleFloor";
        public const string BattleFloorArraySuffix = "_Array";
        public const string BattleFloorEdgeNoise = "FloorEdgeNoise";
        // 서 있는 풀 포기 띠(Docs/설계/165번) - 한 장이 가로 2 : 세로 1이라 정사각형인 바닥 띠와 장 수 계산이 다르다.
        public const string BattleGrassClumps = "GrassClump" + BattleFloorArraySuffix;

        // 양피지 바탕 위 글자색 - 흰 글자·밝은 경고색은 밝은 바탕에서 읽히지 않는다. 경고 두 색은 기획 82번 D4의 노랑·빨강 의미를 유지한 어두운 변형.
        public static readonly Color TextOnParchment = new(0.24f, 0.15f, 0.08f, 1f);
        public static readonly Color WarningOnParchment = new(0.72f, 0.45f, 0f, 1f);
        public static readonly Color DangerOnParchment = new(0.72f, 0.1f, 0.08f, 1f);

        // 테두리(좌·하·우·상, 저장본 픽셀). PanelFrame은 모서리 가죽 조각, ButtonFrame은 둥근 모서리를 덮는 폭, LargePanelFrame은 금속 모서리 장식,
        // 띠(Notice/WarningBanner)는 좌우 리본 끝을 덮는 폭. GaugeFill은 늘려 채우기만 해서 테두리가 없다.
        public static Vector4 FrameBorder(string frameName) => frameName switch
        {
            PanelFrame => new Vector4(36f, 36f, 36f, 36f),
            ButtonFrame => new Vector4(44f, 44f, 44f, 44f),
            LargePanelFrame => new Vector4(52f, 52f, 52f, 52f),
            SpeechBubble => new Vector4(32f, 32f, 32f, 32f),
            GaugeFrame => new Vector4(24f, 16f, 24f, 16f),
            NoticeBanner => new Vector4(44f, 14f, 44f, 14f),
            WarningBanner => new Vector4(44f, 14f, 44f, 14f),
            ToggleBox => new Vector4(24f, 24f, 24f, 24f),
            FormationSlot => new Vector4(20f, 20f, 20f, 20f),
            _ => Vector4.zero,
        };

        public static Sprite LoadIcon(string name) => Load($"{IconsFolder}/{name}.png");
        public static Sprite LoadFrame(string name) => Load($"{FramesFolder}/{name}.png");
        public static Sprite LoadTexture(string name) => Load($"{TexturesFolder}/{name}.png");
        public static Sprite LoadBattleFloor(string name) => Load($"{BattleFloorFolder}/{name}.png");
        public static Texture2DArray LoadBattleFloorArray(string category) => LoadAsset<Texture2DArray>($"{BattleFloorFolder}/{category}{BattleFloorArraySuffix}.png");
        public static Texture2D LoadBattleFloorNoise() => LoadAsset<Texture2D>($"{BattleFloorFolder}/{BattleFloorEdgeNoise}.png");
        public static Texture2DArray LoadBattleGrassClumps() => LoadAsset<Texture2DArray>($"{BattleFloorFolder}/{BattleGrassClumps}.png");

        private static T LoadAsset<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) Debug.LogWarning($"전투 바닥 텍스처를 찾을 수 없다: {path} ({typeof(T).Name} 임포트 여부 확인)");
            return asset;
        }

        private static Sprite Load(string path)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) Debug.LogWarning($"UI 아트 스프라이트를 찾을 수 없다: {path} (스프라이트 임포트 여부 확인)");
            return sprite;
        }
    }
}
