using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 유닛·마차 발밑의 타원 그림자(Docs/설계/169번 §4). 밟힌 자국은 풀 위에만 보이고 지나온 길에도 남아서, 지금 서 있는 자리를 흙 위에서도 알려 주는 표시를 따로 둔다.
    /// 프리팹을 바꾸지 않으려고 뷰가 자식으로 만든다. 부모 크기(체력 비율·몸 크기)는 상쇄해 m 단위로 그린다.
    /// </summary>
    internal sealed class BattleFootShadow
    {
        private const float Opacity = 0.5f;
        private const float HeightRatio = 0.4f;
        // 타원 가운데를 발끝보다 조금 위에 - 아래 끝에 맞추면 몸 앞으로 밀려 보인다.
        private const float LiftMeters = 0.02f;
        private const int TextureSize = 64;

        private static Sprite ellipse;
        private readonly SpriteRenderer renderer;

        public BattleFootShadow(Transform owner)
        {
            var go = new GameObject("FootShadow") { layer = owner.gameObject.layer };
            go.transform.SetParent(owner, false);
            renderer = go.AddComponent<SpriteRenderer>();
        }

        /// <param name="footOffset">부모 중심에서 발까지의 거리(m)</param>
        /// <param name="width">그림자 가로(m)</param>
        public void Place(float footOffset, float width)
        {
            renderer.sprite = Ellipse;
            var perMeter = 1f / renderer.transform.parent.localScale.x;
            renderer.transform.localPosition = new Vector3(0f, (LiftMeters - footOffset) * perMeter, 0f);
            renderer.transform.localScale = new Vector3(width, width * HeightRatio, 1f) * perMeter;
        }

        /// <summary>주인 몸체 바로 뒤. 발보다 앞에 난 풀은 그림자를 가린다.</summary>
        /// <param name="byDepth">앞뒤를 z로 정하는 방식이면 순서 값은 몸체와 같고, 자식이라 z만 조금 뒤로 민다.</param>
        public void SetBodyOrder(int bodyOrder, bool byDepth)
        {
            renderer.sortingOrder = byDepth ? bodyOrder : bodyOrder - 1;
            var position = renderer.transform.localPosition;
            position.z = byDepth ? BattleSortingOrder.DepthStep / renderer.transform.parent.localScale.z : 0f;
            renderer.transform.localPosition = position;
        }

        /// <summary>주인이 사라지는 정도(1 = 온전함)를 따라간다.</summary>
        public void SetBodyAlpha(float alpha) => renderer.color = new Color(0f, 0f, 0f, Opacity * alpha);

        // ??= 대신 == null 확인 - 이유는 BattlePlaceholderSprite와 같다.
        private static Sprite Ellipse => ellipse != null ? ellipse : ellipse = Create();

        private static Sprite Create()
        {
            var texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[TextureSize * TextureSize];
            const float Center = TextureSize * 0.5f;
            for (var i = 0; i < pixels.Length; i++)
            {
                var distance = new Vector2(i % TextureSize + 0.5f - Center, i / TextureSize + 0.5f - Center).magnitude;
                // 경계 2픽셀만 부드럽게 - 카툰 그림이라 번지는 그림자를 쓰지 않는다.
                pixels[i] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01((Center - 1f - distance) * 0.5f) * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, TextureSize, TextureSize), new Vector2(0.5f, 0.5f), TextureSize);
        }
    }
}
