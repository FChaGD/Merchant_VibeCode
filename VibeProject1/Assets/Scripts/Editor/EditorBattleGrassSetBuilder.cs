using UnityEditor;
using UnityEngine;

namespace Game.Core.Editor
{
    /// <summary>
    /// 풀 세트·풀 머티리얼 get-or-create(Docs/설계/165번 §8). 그림·머티리얼 연결만 다시 채우고 조정 값은 덮어쓰지 않는다 -
    /// 재실행해도 인스펙터에서 맞춘 값이 유지된다. Field·배틀 테스트가 함께 쓰는 전투 월드 조립에서 부른다.
    /// </summary>
    internal static class EditorBattleGrassSetBuilder
    {
        private const string AssetPath = "Assets/Prefabs/ScriptableObejct/BattleGrassSet.asset";
        private const string MaterialPath = "Assets/Materials/BattleGrass.mat";
        private const string ShaderPath = "Assets/Shaders/BattleGrass.shader";
        private const string TrailShaderPath = "Assets/Shaders/BattleGrassTrail.shader";

        public static void Wire(BattleGrassView view)
        {
            var so = new SerializedObject(view);
            so.FindProperty("grassSet").objectReferenceValue = EnsureAsset();
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static BattleGrassSet EnsureAsset()
        {
            var grassSet = AssetDatabase.LoadAssetAtPath<BattleGrassSet>(AssetPath);
            if (grassSet == null)
            {
                grassSet = ScriptableObject.CreateInstance<BattleGrassSet>();
                AssetDatabase.CreateAsset(grassSet, AssetPath);
            }

            var so = new SerializedObject(grassSet);
            so.FindProperty("clumps").objectReferenceValue = UIArtAssets.LoadBattleGrassClumps();
            so.FindProperty("material").objectReferenceValue = EnsureMaterial();
            so.FindProperty("trailShader").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Shader>(TrailShaderPath);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(grassSet);
            AssetDatabase.SaveAssetIfDirty(grassSet);
            return grassSet;
        }

        // 자산으로 두고 참조한다 - 런타임 Shader.Find는 빌드에서 셰이더가 빠질 수 있다.
        private static Material EnsureMaterial() => EditorShaderMaterialBuilder.Ensure(MaterialPath, ShaderPath);
    }
}
