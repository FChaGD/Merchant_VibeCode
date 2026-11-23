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

        private void OnPreprocessTexture()
        {
            var isIcon = assetPath.StartsWith(IconsFolder);
            var isFrame = assetPath.StartsWith(FramesFolder);
            if (!isIcon && !isFrame) return;

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;

            if (isFrame) importer.spriteBorder = UIArtAssets.FrameBorder(System.IO.Path.GetFileNameWithoutExtension(assetPath));
        }
    }
}
