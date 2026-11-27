using UnityEditor;
using UnityEngine;

namespace Game.Core.Editor
{
    /// <summary>
    /// 바닥 세트·바닥 머티리얼 get-or-create(Docs/설계/121번 §6.3). 텍스처·머티리얼 연결은 매번 다시 채우고, 조정 값(비율·노이즈·셰이더)은
    /// 인스펙터에서 바꾼 값을 지우지 않도록 건드리지 않는다 - 재실행해도 사용자가 맞춘 값이 유지된다.
    /// Bootstrap(맵 매니저)·Field·배틀 테스트(바닥 뷰) 인스톨러가 함께 쓰므로 어느 한 인스톨러 안에 두지 않는다.
    /// 머티리얼은 자산으로 두고 참조한다 - 런타임 Shader.Find는 빌드에서 셰이더가 빠질 수 있다.
    /// </summary>
    internal static class EditorBattleFloorSetBuilder
    {
        private const string AssetPath = "Assets/Prefabs/ScriptableObejct/BattleFloorSet.asset";
        private const string MaterialPath = "Assets/Materials/BattleFloorSplat.mat";
        private const string ShaderPath = "Assets/Shaders/BattleFloorSplat.shader";

        public static BattleFloorSet EnsureAsset()
        {
            var floorSet = AssetDatabase.LoadAssetAtPath<BattleFloorSet>(AssetPath);
            if (floorSet == null)
            {
                floorSet = ScriptableObject.CreateInstance<BattleFloorSet>();
                AssetDatabase.CreateAsset(floorSet, AssetPath);
            }

            var so = new SerializedObject(floorSet);
            so.FindProperty("grass").objectReferenceValue = UIArtAssets.LoadBattleFloorArray("Grass");
            so.FindProperty("weed").objectReferenceValue = UIArtAssets.LoadBattleFloorArray("Weed");
            so.FindProperty("flower").objectReferenceValue = UIArtAssets.LoadBattleFloorArray("Flower");
            so.FindProperty("dirt").objectReferenceValue = UIArtAssets.LoadBattleFloorArray("Dirt");
            so.FindProperty("edgeNoise").objectReferenceValue = UIArtAssets.LoadBattleFloorNoise();
            so.FindProperty("material").objectReferenceValue = EnsureMaterial();
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(floorSet);
            AssetDatabase.SaveAssetIfDirty(floorSet);
            return floorSet;
        }

        /// <summary>바닥 머티리얼 자산. 셰이더가 없으면(임포트 실패) null - 뷰는 경고 후 바닥 없이 진행한다.</summary>
        public static Material EnsureMaterial()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (shader == null)
            {
                Debug.LogWarning($"전투 바닥 셰이더를 찾을 수 없다: {ShaderPath}");
                return null;
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
                EditorUtility.SetDirty(material);
            }
            AssetDatabase.SaveAssetIfDirty(material);
            return material;
        }

        /// <summary>배치 맵이 없을 때 깔 단일 그림 - 잔디 첫 장.</summary>
        public static Sprite LoadFallbackSprite() => UIArtAssets.LoadBattleFloor("Grass_1");
    }
}
