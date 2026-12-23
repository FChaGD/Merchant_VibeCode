using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Game.Core.Editor.Art
{
    /// <summary>
    /// 근접 공격 궤적 그림을 채택 공간으로 가져와 라이브러리 항목에 연결한다(설계 155 §5.1). 재실행 안전(덮어쓰기·같은 항목 갱신·빠진 그림 삭제).
    /// 원본은 추출 스크립트(ArtSource/UnitAnim/attack_fx/extract.py)가 원본 공격 프레임에서 궤적만 떼어 같은 이름(fNN.png)으로 둔 것이다 -
    /// 같은 이름의 원본 공격 프레임 스프라이트의 PPU·피벗을 그대로 써서, 공격자 그림 자리에 같은 배율로 놓으면 원본과 같은 자리에 나온다.
    /// 대부분 빈 여백이라 궤적 부분만 잘라 넣고 피벗을 자른 만큼 옮긴다(자리 불변). BC7 압축은 가로세로가 4의 배수여야 해서 그 크기로 맞춘다.
    /// 대상 종류는 원본 하위 폴더 이름이다 - 새 근접 유닛은 폴더만 추가하면 된다.
    /// 아틀라스에는 넣지 않는다(투사체 그림과 같음 - 아틀라스는 클립·파츠 그림만 묶는다).
    /// </summary>
    public static class UnitAttackEffectImporter
    {
        private const string SourceRoot = "attack_fx/out";
        // 잘라낸 가장자리가 보간으로 끊겨 보이지 않게 남기는 여백(픽셀).
        private const int TrimPadding = 2;

        [MenuItem("Tools/Game/Art/Import Unit Attack Effects")]
        public static void ImportAll()
        {
            var root = Path.Combine(UnitAnimTimingFile.RootPath, SourceRoot);
            if (!Directory.Exists(root))
            {
                Debug.LogError($"[공격 이펙트] 원본 폴더 없음: {root}");
                return;
            }
            var report = string.Join("\n", Directory.GetDirectories(root).Select(Path.GetFileName).OrderBy(n => n, System.StringComparer.Ordinal).Select(Import));
            Debug.Log("[공격 이펙트] " + report);
        }

        public static string Import(string unitKind)
        {
            var library = UnitAnimationExporter.LoadLibrary();
            var entry = library != null ? library.FindEntry(unitKind) : null;
            if (entry == null) return $"{unitKind}: 라이브러리 항목 없음";
            var sourceDir = Path.Combine(UnitAnimTimingFile.RootPath, SourceRoot, unitKind);
            if (!Directory.Exists(sourceDir)) return $"{unitKind}: 원본 없음 {sourceDir}";

            var attackFolder = UnitAnimationExporter.ClipFolder(unitKind, UnitAnimatorNames.Attack);
            var folder = $"{UnitAnimationExporter.OutputRoot}/{unitKind}/Effect";
            UnitAnimationExporter.EnsureFolder(folder);
            var names = Directory.GetFiles(sourceDir, "f*.png").Select(Path.GetFileName).OrderBy(n => n).ToList();
            foreach (var stale in Directory.GetFiles(folder, "*.png").Select(Path.GetFileName).Except(names))
                AssetDatabase.DeleteAsset($"{folder}/{stale}");

            var sprites = new System.Collections.Generic.List<Sprite>();
            foreach (var name in names)
            {
                var frame = AssetDatabase.LoadAssetAtPath<Sprite>($"{attackFolder}/{name}");
                if (frame == null) return $"{unitKind}: 같은 이름 원본 프레임 없음 {attackFolder}/{name} - PPU·피벗을 정할 수 없다";
                var dest = $"{folder}/{name}";
                var pivot = WriteTrimmed(Path.Combine(sourceDir, name), dest, frame);
                if (pivot == null) return $"{unitKind}: {name}이 비었거나 원본 프레임과 크기가 다르다";
                AssetDatabase.ImportAsset(dest, ImportAssetOptions.ForceSynchronousImport);

                var importer = (TextureImporter)AssetImporter.GetAtPath(dest);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.spritePixelsPerUnit = frame.pixelsPerUnit;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = pivot.Value;
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
                sprites.Add(AssetDatabase.LoadAssetAtPath<Sprite>(dest));
            }

            entry.SetAttackEffect(sprites);
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            return $"{unitKind}: {sprites.Count}장 ({string.Join(", ", names)})";
        }

        // 궤적이 있는 부분만 저장하고 그 그림 기준 피벗(0~1, 범위 밖일 수 있음)을 돌려준다. 빈 그림이거나 원본 프레임과 캔버스가 다르면 null.
        private static Vector2? WriteTrimmed(string source, string dest, Sprite frame)
        {
            var full = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Texture2D trimmed = null;
            try
            {
                full.LoadImage(File.ReadAllBytes(source));
                if (full.width != Mathf.RoundToInt(frame.rect.width) || full.height != Mathf.RoundToInt(frame.rect.height)) return null;
                var pixels = full.GetPixels32();
                int xMin = full.width, yMin = full.height, xMax = -1, yMax = -1;
                for (var i = 0; i < pixels.Length; i++)
                {
                    if (pixels[i].a == 0) continue;
                    int x = i % full.width, y = i / full.width;
                    xMin = Mathf.Min(xMin, x);
                    xMax = Mathf.Max(xMax, x);
                    yMin = Mathf.Min(yMin, y);
                    yMax = Mathf.Max(yMax, y);
                }
                if (xMax < 0) return null;
                xMin -= TrimPadding;
                yMin -= TrimPadding;
                var width = (xMax + TrimPadding - xMin + 4) / 4 * 4;
                var height = (yMax + TrimPadding - yMin + 4) / 4 * 4;

                // 여백이 원본 캔버스 밖으로 나가면 투명으로 채운다.
                var kept = new Color32[width * height];
                for (var y = 0; y < height; y++)
                for (var x = 0; x < width; x++)
                {
                    int sx = x + xMin, sy = y + yMin;
                    if (sx >= 0 && sx < full.width && sy >= 0 && sy < full.height) kept[y * width + x] = pixels[sy * full.width + sx];
                }
                trimmed = new Texture2D(width, height, TextureFormat.RGBA32, false);
                trimmed.SetPixels32(kept);
                File.WriteAllBytes(dest, trimmed.EncodeToPNG());
                return new Vector2((frame.pivot.x - xMin) / width, (frame.pivot.y - yMin) / height);
            }
            finally
            {
                Object.DestroyImmediate(full);
                if (trimmed != null) Object.DestroyImmediate(trimmed);
            }
        }
    }
}
