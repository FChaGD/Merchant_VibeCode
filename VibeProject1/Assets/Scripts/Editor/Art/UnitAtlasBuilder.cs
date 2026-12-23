using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;
using Object = UnityEngine.Object;

namespace Game.Core.Editor.Art
{
    /// <summary>
    /// 유닛 종류마다 아틀라스 1개(BC7)를 만들고 갱신한다(설계 151). 폴더째 묶지 않고 클립이 실제로 쓰는 프레임만 묶는 이유: 채택 폴더에는
    /// Animation 창에서 바꿔 쓸 수 있게 안 쓰는 프레임도 전부 들어 있다(설계 126). 원본 프레임은 무압축으로 둔다 - 두 번 압축되면 화질이 떨어진다.
    /// 목록·설정이 이미 같으면 파일을 쓰지 않는다(재실행 안전).
    /// 파츠 방식(설계 153 §6.5)은 종류마다 아틀라스를 하나 더 둔다 - 파츠 그림은 클립이 아니라 파츠 프리팹의 렌더러가 참조하므로 프리팹에서 모은다.
    /// </summary>
    public static class UnitAtlasBuilder
    {
        private const string Platform = "Standalone";
        private const int MaxSize = 4096;

        // 회전·윤곽 기준 묶기는 끈다 - 정비창 UGUI Image는 사각형으로 그려 옆 프레임이 비치거나 돌아가 보일 수 있다.
        private static readonly SpriteAtlasPackingSettings Packing = new()
        {
            blockOffset = 1,
            enableRotation = false,
            enableTightPacking = false,
            enableAlphaDilation = true,
            padding = 4,
        };

        public static string AtlasPath(string unitKind)
            => $"{UnitAnimationExporter.OutputRoot}/{unitKind}/{unitKind}_{UnitAnimationExporter.View}.spriteatlasv2";

        public static string PartsAtlasPath(string unitKind)
            => $"{UnitPartsImporter.PartsFolder(unitKind)}/{unitKind}_Parts.spriteatlasv2";

        // Animation 창에서 클립의 프레임을 바꾼 뒤에 실행한다 - 빠진 프레임은 그림이 정상으로 나와 화면으로는 알 수 없다.
        [MenuItem("Tools/Game/Art/Update Unit Atlases")]
        public static void UpdateAll()
        {
            var library = UnitAnimationExporter.LoadLibrary();
            if (library == null)
            {
                Debug.LogWarning("[유닛 아틀라스] 유닛 애니메이션 라이브러리가 없다.");
                return;
            }
            var changed = library.Entries.Where(e => e != null && UpdateKind(e.UnitKind)).Select(e => e.UnitKind).ToList();
            Debug.Log(changed.Count > 0 ? $"[유닛 아틀라스] 갱신한 종류: {string.Join(", ", changed)}" : "[유닛 아틀라스] 모든 종류가 이미 최신이다.");
        }

        /// <returns>에셋을 고쳤는지</returns>
        public static bool UpdateKind(string unitKind)
        {
            var changed = UpdateAtlas(unitKind, AtlasPath(unitKind), UsedSprites(unitKind));
            changed |= UpdateAtlas(unitKind, PartsAtlasPath(unitKind), UsedPartSprites(unitKind));
            return changed;
        }

        private static bool UpdateAtlas(string unitKind, string path, Object[] sprites)
        {
            // 쓰는 그림이 없어진 종류의 옛 아틀라스는 지운다 - 남겨 두면 빌드에 계속 들어간다.
            if (sprites.Length == 0) return AssetDatabase.LoadAssetAtPath<SpriteAtlas>(path) != null && AssetDatabase.DeleteAsset(path);

            var changed = WritePackables(path, sprites);
            changed |= WriteSettings(path);
            PackAndWarnPages(unitKind, path); // 목록이 그대로여도 그림이 커져 페이지가 늘 수 있다.
            return changed;
        }

        // 궁수 옆모습처럼 공격 때만 켜지는 파츠도 프리팹에 꺼진 렌더러로 들어 있어 함께 모인다.
        private static Object[] UsedPartSprites(string unitKind)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(UnitPartsImporter.PrefabPath(unitKind));
            if (prefab == null) return Array.Empty<Object>();
            return prefab.GetComponentsInChildren<SpriteRenderer>(true).Select(r => r.sprite).Where(s => s != null).Distinct()
                .Cast<Object>().OrderBy(AssetDatabase.GetAssetPath, StringComparer.Ordinal).ToArray();
        }

        private static Object[] UsedSprites(string unitKind)
        {
            var folder = $"{UnitAnimationExporter.OutputRoot}/{unitKind}/{UnitAnimationExporter.View}";
            if (!AssetDatabase.IsValidFolder(folder)) return Array.Empty<Object>();

            var sprites = new HashSet<Object>();
            foreach (var guid in AssetDatabase.FindAssets("t:AnimationClip", new[] { folder }))
            {
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(AssetDatabase.GUIDToAssetPath(guid));
                foreach (var binding in AnimationUtility.GetObjectReferenceCurveBindings(clip))
                foreach (var key in AnimationUtility.GetObjectReferenceCurve(clip, binding))
                    if (key.value is Sprite sprite) sprites.Add(sprite);
            }
            return sprites.OrderBy(AssetDatabase.GetAssetPath, StringComparer.Ordinal).ToArray();
        }

        private static bool WritePackables(string path, Object[] sprites)
        {
            var existing = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(path);
            if (existing != null && new HashSet<Object>(existing.GetPackables()).SetEquals(sprites)) return false;

            // 같은 경로에 덮어써도 설정(.meta)과 GUID는 그대로다.
            var asset = new SpriteAtlasAsset();
            asset.Add(sprites);
            SpriteAtlasAsset.Save(asset, path);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            return true;
        }

        private static bool WriteSettings(string path)
        {
            var importer = (SpriteAtlasImporter)AssetImporter.GetAtPath(path);
            var texture = importer.textureSettings;
            texture.generateMipMaps = false;
            texture.readable = false;
            texture.sRGB = true;
            texture.filterMode = FilterMode.Bilinear;
            var platform = importer.GetPlatformSettings(Platform);

            var same = importer.includeInBuild && importer.packingSettings.Equals(Packing) && importer.textureSettings.Equals(texture)
                && platform.overridden && platform.maxTextureSize == MaxSize && platform.format == TextureImporterFormat.BC7 && platform.compressionQuality == 100;
            if (same) return false;

            importer.includeInBuild = true;
            importer.packingSettings = Packing;
            importer.textureSettings = texture;
            platform.overridden = true;
            platform.maxTextureSize = MaxSize;
            platform.format = TextureImporterFormat.BC7;
            platform.compressionQuality = 100;
            importer.SetPlatformSettings(platform);
            importer.SaveAndReimport();
            return true;
        }

        private static void PackAndWarnPages(string unitKind, string path)
        {
            var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(path);
            SpriteAtlasUtility.PackAtlases(new[] { atlas }, EditorUserBuildSettings.activeBuildTarget, false);

            var packed = new Sprite[atlas.spriteCount];
            atlas.GetSprites(packed); // 복제본을 돌려준다 - 확인 뒤 지운다.
            var pages = packed.Select(s => s.texture).Distinct().Count();
            foreach (var sprite in packed) Object.DestroyImmediate(sprite);
            if (pages > 1) Debug.LogWarning($"[유닛 아틀라스] {unitKind}: {MaxSize} 한 장에 다 들어가지 않아 {pages}장으로 나뉘었다.");
        }
    }

    // 메뉴 실행을 잊어도 빌드에는 빠짐없이 들어가게 한다(설계 151 §6.3).
    internal sealed class UnitAtlasBuildStep : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;
        public void OnPreprocessBuild(BuildReport report) => UnitAtlasBuilder.UpdateAll();
    }
}
