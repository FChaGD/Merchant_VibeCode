using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 구름 무늬 몇 장을 게임이 끝날 때까지 보관한다(Docs/설계/170번 §4). 무늬는 항상 같은 상수 자료라 상행마다 다시 만들 이유가 없다 -
    /// 필드 로딩이 미리 만들고, 로딩을 거치지 않으면(배틀 테스트) 고른 장만 그 자리에서 만든다.
    /// </summary>
    internal static class BattleCloudLibrary
    {
        public const int Count = 4;
        private const int FirstSeed = 169;
        // 무늬 하나가 시드 3개(겹친 노이즈)를 쓴다 - 장끼리 겹치지 않게 띄운다.
        private const int SeedStep = 10;

        private static readonly byte[][] ranks = new byte[Count][];
        private static readonly Texture2D[] textures = new Texture2D[Count];

        public static bool IsReady(int index) => ranks[index] != null && textures[index] != null;
        public static byte[] Ranks(int index) => ranks[index] ??= BattleCloudMap.Build(FirstSeed + index * SeedStep);
        // ??= 대신 == null 확인 - 이유는 BattlePlaceholderSprite와 같다.
        public static Texture2D Texture(int index) => textures[index] != null ? textures[index] : textures[index] = CreateTexture(index);

        public static void Release()
        {
            Application.quitting -= Release;
            for (var i = 0; i < Count; i++)
            {
                if (textures[i] != null) Object.DestroyImmediate(textures[i]);
                textures[i] = null;
                ranks[i] = null;
            }
        }

        private static Texture2D CreateTexture(int index)
        {
            var texture = new Texture2D(BattleCloudMap.Size, BattleCloudMap.Size, TextureFormat.R8, false, true)
            {
                name = "BattleCloud" + index, hideFlags = HideFlags.DontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Repeat
            };
            texture.SetPixelData(Ranks(index), 0);
            texture.Apply(false, true);
            // DontSave 그림은 에디터에서 Play를 끝내도 남는다.
            Application.quitting -= Release;
            Application.quitting += Release;
            return texture;
        }
    }
}
