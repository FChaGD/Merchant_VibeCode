using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

namespace Game.Core.Tests
{
    /// <summary>
    /// 유닛 아틀라스 에셋 검사(설계 151 §7). 아틀라스에서 빠진 프레임도 그림은 정상으로 나오고 무압축 텍스처만 따로 올라가므로 화면으로는
    /// 알 수 없다. 실패하면 Tools/Game/Art/Update Unit Atlases를 실행한다.
    /// </summary>
    public class UnitAtlasAssetTests
    {
        private const string Root = "Assets/Art/Units";
        private const string Hint = " - Tools/Game/Art/Update Unit Atlases 실행";

        private static IEnumerable<string> KindsWithArt()
            => AssetDatabase.LoadAssetAtPath<UnitAnimatorLibrary>(Root + "/UnitAnimatorLibrary.asset").Entries
                .Where(e => e != null && e.Front != null).Select(e => e.UnitKind);

        [TestCaseSource(nameof(KindsWithArt))]
        public void Atlas_PacksExactlyFramesUsedByClips(string kind)
        {
            var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(AtlasPath(kind));
            Assert.IsNotNull(atlas, kind + ": 아틀라스 없음" + Hint);

            var used = AssetDatabase.FindAssets("t:AnimationClip", new[] { $"{Root}/{kind}/Front" })
                .Select(g => AssetDatabase.LoadAssetAtPath<AnimationClip>(AssetDatabase.GUIDToAssetPath(g)))
                .SelectMany(clip => AnimationUtility.GetObjectReferenceCurveBindings(clip)
                    .SelectMany(b => AnimationUtility.GetObjectReferenceCurve(clip, b)))
                .Select(k => k.value).OfType<Sprite>().Select(AssetDatabase.GetAssetPath).Distinct();
            CollectionAssert.AreEquivalent(used, atlas.GetPackables().Select(AssetDatabase.GetAssetPath), kind + Hint);
        }

        [TestCaseSource(nameof(KindsWithArt))]
        public void Atlas_SettingsFitPcBuildAndUiImage(string kind)
        {
            var importer = AssetImporter.GetAtPath(AtlasPath(kind)) as SpriteAtlasImporter;
            Assert.IsNotNull(importer, kind + ": 아틀라스 없음" + Hint);

            var pc = importer.GetPlatformSettings("Standalone");
            Assert.IsTrue(pc.overridden);
            Assert.AreEqual(TextureImporterFormat.BC7, pc.format);
            Assert.IsTrue(importer.includeInBuild);
            Assert.IsFalse(importer.packingSettings.enableRotation, "정비창 UI 이미지에서 돌아가 보인다");
            Assert.IsFalse(importer.packingSettings.enableTightPacking, "정비창 UI 이미지에 옆 프레임이 비친다");
        }

        private static string AtlasPath(string kind) => $"{Root}/{kind}/{kind}_Front.spriteatlasv2";

        // ===== 파츠 아틀라스(설계 153 §6.5) - 파츠 프리팹 렌더러가 쓰는 그림 전부(공격 때만 켜지는 파츠 포함) =====
        // 파츠가 없는 동안(가져오기 전·롤백 후)에도 통과해야 해서 종류별 케이스 대신 한 테스트에서 돈다(빈 케이스 목록은 실패로 보고된다).

        private static string PartsAtlasPath(string kind) => $"{Root}/{kind}/Parts/{kind}_Parts.spriteatlasv2";

        [Test]
        public void PartsAtlas_PacksExactlyPrefabSpritesWithPcSettings()
        {
            var entries = AssetDatabase.LoadAssetAtPath<UnitAnimatorLibrary>(Root + "/UnitAnimatorLibrary.asset").Entries
                .Where(e => e != null && e.PartsRig != null);
            foreach (var entry in entries)
            {
                var kind = entry.UnitKind;
                var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(PartsAtlasPath(kind));
                Assert.IsNotNull(atlas, kind + ": 파츠 아틀라스 없음" + Hint);
                var used = entry.PartsRig.GetComponentsInChildren<SpriteRenderer>(true).Select(r => r.sprite).Where(s => s != null)
                    .Select(AssetDatabase.GetAssetPath).Distinct();
                CollectionAssert.AreEquivalent(used, atlas.GetPackables().Select(AssetDatabase.GetAssetPath), kind + Hint);

                var importer = (SpriteAtlasImporter)AssetImporter.GetAtPath(PartsAtlasPath(kind));
                Assert.AreEqual(TextureImporterFormat.BC7, importer.GetPlatformSettings("Standalone").format, kind);
                Assert.IsTrue(importer.includeInBuild, kind);
                Assert.IsFalse(importer.packingSettings.enableRotation, kind + ": 정비창 UI 이미지에서 돌아가 보인다");
                Assert.IsFalse(importer.packingSettings.enableTightPacking, kind + ": 정비창 UI 이미지에 옆 파츠가 비친다");
            }
        }
    }
}
