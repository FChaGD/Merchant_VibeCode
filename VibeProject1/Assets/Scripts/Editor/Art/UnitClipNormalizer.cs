using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Game.Core.Editor.Art
{
    /// <summary>
    /// 한 유닛 종류의 모든 동작 프레임(Assets/Art/Units/종류/Front/동작/f*.png)을 같은 캔버스·밀도·기준점으로 고쳐 저장한다(설계 129 §5.5).
    /// 실행 중·부팅 중 보정을 두지 않고 에셋 자체를 고치는 이유: 정비창 UGUI Image는 기준점을 무시해 클립마다 다른 규격이면 동작 전환 때 캐릭터가 튄다.
    /// 같은 경로에 덮어써 클립의 프레임 참조(GUID)는 그대로다. 화살 그림(Projectile)은 대상이 아니다. 이미 통일된 종류는 파일을 쓰지 않는다(재실행 안전).
    /// 원본 작업 공간(ArtSource)은 건드리지 않는다.
    /// </summary>
    public static class UnitClipNormalizer
    {
        private const string ProjectileFolderName = "Projectile";

        [MenuItem("Tools/Game/Art/Normalize Unit Clips")]
        public static void NormalizeAll()
        {
            var library = UnitAnimationExporter.LoadLibrary();
            if (library == null)
            {
                Debug.LogWarning("[규격 통일] 유닛 애니메이션 라이브러리가 없다.");
                return;
            }
            var changed = new List<string>();
            foreach (var entry in library.Entries.Where(e => e != null))
                if (NormalizeKind(entry.UnitKind)) changed.Add(entry.UnitKind);
            Debug.Log(changed.Count > 0 ? $"[규격 통일] 고친 종류: {string.Join(", ", changed)}" : "[규격 통일] 모든 종류가 이미 통일돼 있다.");
        }

        /// <returns>파일을 고쳤는지</returns>
        public static bool NormalizeKind(string unitKind)
        {
            var paths = FramePaths(unitKind);
            if (paths.Count == 0) return false;

            var frames = new List<UnitClipNormalizeMath.Frame>(paths.Count);
            foreach (var path in paths)
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                var size = ReadPngSize(path);
                frames.Add(new UnitClipNormalizeMath.Frame(size, settings.spritePivot, importer.spritePixelsPerUnit));
            }

            var plan = UnitClipNormalizeMath.Build(frames);
            if (plan.AlreadyUniform) return false;

            for (var i = 0; i < paths.Count; i++)
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try
                {
                    tex.LoadImage(File.ReadAllBytes(paths[i]));
                    var placement = plan.Placements[i];
                    var scaled = UnitClipNormalizeMath.Downscale(tex.GetPixels32(), tex.width, tex.height, placement.ScaledSize.x, placement.ScaledSize.y);
                    var pixels = UnitClipNormalizeMath.Place(scaled, placement.ScaledSize, plan.Canvas, placement.Offset);
                    var output = new Texture2D(plan.Canvas.x, plan.Canvas.y, TextureFormat.RGBA32, false);
                    try
                    {
                        output.SetPixels32(pixels);
                        File.WriteAllBytes(paths[i], output.EncodeToPNG());
                    }
                    finally
                    {
                        Object.DestroyImmediate(output);
                    }
                }
                finally
                {
                    Object.DestroyImmediate(tex);
                }
            }

            foreach (var path in paths)
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.spritePixelsPerUnit = plan.TargetPpu;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = plan.Pivot01;
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
            }
            Debug.Log($"[규격 통일] {unitKind}: 프레임 {paths.Count}장 → {plan.Canvas.x}×{plan.Canvas.y}px, 밀도 {plan.TargetPpu}, 기준점 ({plan.Pivot01.x:0.####}, {plan.Pivot01.y:0.####})");
            return true;
        }

        private static List<string> FramePaths(string unitKind)
        {
            var root = $"{UnitAnimationExporter.OutputRoot}/{unitKind}/{UnitAnimationExporter.View}";
            if (!Directory.Exists(root)) return new List<string>();
            return Directory.GetDirectories(root)
                .Where(d => Path.GetFileName(d) != ProjectileFolderName)
                .SelectMany(d => Directory.GetFiles(d, "f*.png"))
                .Select(p => p.Replace('\\', '/'))
                .OrderBy(p => p, System.StringComparer.Ordinal)
                .ToList();
        }

        // PNG 헤더(IHDR)의 가로·세로 - 텍스처를 통째로 읽지 않고 크기만 본다.
        private static Vector2Int ReadPngSize(string path)
        {
            using var stream = File.OpenRead(path);
            var header = new byte[24];
            stream.Read(header, 0, header.Length);
            int ReadInt(int offset) => (header[offset] << 24) | (header[offset + 1] << 16) | (header[offset + 2] << 8) | header[offset + 3];
            return new Vector2Int(ReadInt(16), ReadInt(20));
        }
    }
}
