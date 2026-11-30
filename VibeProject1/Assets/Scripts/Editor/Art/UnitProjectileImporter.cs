using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.Core.Editor.Art
{
    /// <summary>
    /// 원거리 유닛의 투사체 그림을 채택 공간으로 가져와 라이브러리 항목에 연결한다(설계 128 §5.5). 재실행 안전(덮어쓰기·같은 항목 갱신).
    /// 크기는 그 종류 공격 클립과 같은 축척(공격 첫 프레임 PPU) - 그림 속 활에 걸린 화살과 같은 길이로 보인다. 피벗은 촉 끝이라 촉이 대상에 닿는 순간이 도착.
    /// 지금 투사체 그림은 궁수 화살 하나라 메뉴를 하나만 둔다 - 종류가 늘면 이 표에 줄을 더한다.
    /// </summary>
    public static class UnitProjectileImporter
    {
        private static readonly (string kind, string source, Vector2 launchOffset)[] Projectiles =
        {
            // 발사 오프셋 = 궁수 공격 15번(발사) 프레임의 활 손 위치 - 피벗(머리 폭 중심·몸 가운데) 기준 (-187, -58)px ÷ PPU 363(2026-11-29 측정).
            ("Archer", "projectile/archer_arrow.png", new Vector2(-0.52f, -0.16f)),
        };

        [MenuItem("Tools/Game/Art/Import Unit Projectiles")]
        public static void ImportAll()
        {
            var report = "";
            foreach (var (kind, source, offset) in Projectiles) report += Import(kind, source, offset) + "\n";
            Debug.Log("[투사체 그림] " + report.Trim());
        }

        public static string Import(string unitKind, string sourceRelative, Vector2 launchOffset)
        {
            var library = UnitAnimationExporter.LoadLibrary();
            var entry = library != null ? library.FindEntry(unitKind) : null;
            if (entry == null) return $"{unitKind}: 라이브러리 항목 없음 - 먼저 동작을 채택 내보내기하라";
            var attackFirst = AssetDatabase.LoadAssetAtPath<Sprite>(UnitAnimationExporter.ClipFolder(unitKind, UnitAnimatorNames.Attack) + "/f01.png");
            if (attackFirst == null) return $"{unitKind}: 공격 클립 없음 - 크기 기준(공격 PPU)을 정할 수 없다";
            var sourcePath = Path.Combine(UnitAnimTimingFile.RootPath, sourceRelative);
            if (!File.Exists(sourcePath)) return $"{unitKind}: 원본 없음 {sourcePath}";

            var folder = $"{UnitAnimationExporter.OutputRoot}/{unitKind}/Projectile";
            UnitAnimationExporter.EnsureFolder(folder);
            var dest = $"{folder}/{Path.GetFileName(sourcePath)}";
            File.Copy(sourcePath, dest, true);
            AssetDatabase.ImportAsset(dest, ImportAssetOptions.ForceSynchronousImport);

            var importer = (TextureImporter)AssetImporter.GetAtPath(dest);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.spritePixelsPerUnit = attackFirst.pixelsPerUnit;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = new Vector2(1f, 0.5f);
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();

            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(dest);
            entry.SetProjectile(sprite, launchOffset);
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            return $"{unitKind}: {dest} (PPU {attackFirst.pixelsPerUnit:0}, 길이 {sprite.rect.width / attackFirst.pixelsPerUnit:0.00}m, 발사 오프셋 {launchOffset})";
        }
    }
}
