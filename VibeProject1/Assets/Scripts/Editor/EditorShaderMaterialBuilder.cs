using UnityEditor;
using UnityEngine;

namespace Game.Core.Editor
{
    /// <summary>셰이더 하나짜리 머티리얼 자산 get-or-create. 바닥·풀 빌더가 함께 쓴다 - 셰이더 교체 때 다시 연결하는 처리가 한쪽에서 빠지지 않게.</summary>
    internal static class EditorShaderMaterialBuilder
    {
        /// <summary>셰이더가 없으면(임포트 실패) 경고 후 null. 조정 값은 덮어쓰지 않는다.</summary>
        public static Material Ensure(string materialPath, string shaderPath)
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(shaderPath);
            if (shader == null)
            {
                Debug.LogWarning($"셰이더를 찾을 수 없다: {shaderPath}");
                return null;
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, materialPath);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
                EditorUtility.SetDirty(material);
            }
            AssetDatabase.SaveAssetIfDirty(material);
            return material;
        }
    }
}
