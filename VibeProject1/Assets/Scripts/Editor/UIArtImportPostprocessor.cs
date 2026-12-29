using UnityEditor;
using UnityEngine;

namespace Game.Core.Editor
{
    /// <summary>
    /// AI 생성 UI 아트(기획 117번)의 임포트 설정을 파일 위치로 정한다 - .meta를 손으로 고치지 않고, 파일을 다시 넣거나
    /// 재생성본으로 바꿔도 같은 설정(스프라이트·밉맵 없음·9-slice 테두리)이 다시 적용되게 하기 위함.
    /// 테두리 값은 저장본 픽셀 기준(PanelFrame 256폭·ButtonFrame 384폭)이라 프레임 이미지를 다른 크기로 다시 저장하면 함께 고친다.
    /// </summary>
    internal sealed class UIArtImportPostprocessor : AssetPostprocessor
    {
        private const string IconsFolder = UIArtAssets.IconsFolder + "/";
        private const string FramesFolder = UIArtAssets.FramesFolder + "/";
        private const string TexturesFolder = UIArtAssets.TexturesFolder + "/";
        private const float TexturePixelsPerUnit = 256f;

        private void OnPreprocessTexture()
        {
            var isIcon = assetPath.StartsWith(IconsFolder);
            var isFrame = assetPath.StartsWith(FramesFolder);
            var isTexture = assetPath.StartsWith(TexturesFolder);
            if (!isIcon && !isFrame && !isTexture) return;

            var importer = (TextureImporter)assetImporter;
            if (isTexture && TryApplyBattleFloorShaderTexture(importer)) return;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;

            if (isFrame) importer.spriteBorder = UIArtAssets.FrameBorder(System.IO.Path.GetFileNameWithoutExtension(assetPath));

            // 월드 타일(전투 바닥 등, 기획 118번) - 한 장이 1월드 단위가 되게 PPU를 저장본 폭(256)에 맞춘다. 기존 흰 사각형 타일(1단위)을
            // 같은 크기 배율로 바꿔 끼우기 위함. 멀리서 보는 월드 텍스처라 밉맵을 켠다.
            if (isTexture)
            {
                importer.spritePixelsPerUnit = TexturePixelsPerUnit;
                importer.mipmapEnabled = true;
            }

            // 상행 지도 도로·바탕(설계 134 §3) - Image Tiled로 한 장을 반복해 그린다. 반복(Repeat) 랩이어야 Unity가 한 장짜리 메시로
            // 이음새 없이 반복하고, 촘촘한(Tight) 메시는 Tiled에서 쓸 수 없어 FullRect로 둔다.
            if (isTexture && IsTiledMapTexture(assetPath))
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
            }
        }

        private static bool IsTiledMapTexture(string path)
        {
            var name = System.IO.Path.GetFileNameWithoutExtension(path);
            return name == UIArtAssets.MapRoad || name == UIArtAssets.MapParchment;
        }

        // 스플랫 셰이더가 직접 읽는 전투 바닥 텍스처(Docs/설계/121번 §6.2) - Sprite가 아니고 반복(repeat)으로 읽어야 해서 이 폴더의 Sprite 규칙에서 뺀다.
        // 띠({분류}_Array)는 세로로 이은 장 수만큼 2D Array로 자르고, 경계 노이즈는 색 보정 없이(Linear) 값 그대로 보존한다.
        private bool TryApplyBattleFloorShaderTexture(TextureImporter importer)
        {
            var name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            var isArray = name.EndsWith(UIArtAssets.BattleFloorArraySuffix);
            var isNoise = name == UIArtAssets.BattleFloorEdgeNoise;
            if (!isArray && !isNoise) return false;

            importer.textureType = TextureImporterType.Default;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Bilinear;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.npotScale = TextureImporterNPOTScale.None;
            if (isNoise)
            {
                importer.sRGBTexture = false;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                return true;
            }

            importer.sRGBTexture = true;
            importer.mipmapEnabled = true;
            importer.GetSourceTextureWidthAndHeight(out var width, out var height);
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.textureShape = TextureImporterShape.Texture2DArray;
            settings.flipbookColumns = 1;
            settings.flipbookRows = width > 0 ? Mathf.Max(1, height / width) : 1;
            // 풀 포기는 투명 배경이고 반복하지 않는다 - 반복이면 잎 끝 위로 뿌리가 번져 보인다.
            if (name == UIArtAssets.BattleGrassClumps)
            {
                settings.flipbookRows = Mathf.Max(1, height * 2 / width);
                settings.wrapMode = TextureWrapMode.Clamp;
                settings.alphaSource = TextureImporterAlphaSource.FromInput;
                settings.alphaIsTransparency = true;
            }
            importer.SetTextureSettings(settings);
            return true;
        }
    }
}
