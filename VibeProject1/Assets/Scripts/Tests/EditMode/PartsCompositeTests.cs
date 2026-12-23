using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>
    /// 반투명 파츠 합성 - 겹친 파츠가 비치지 않아야 한다. 화면으로는 페이드하는 짧은 순간에만 보여 놓치기 쉬워 픽셀로 고정한다.
    /// </summary>
    public class PartsCompositeTests
    {
        private readonly List<Object> created = new();
        private GameObject rig;
        private SpriteRenderer back, front;

        [SetUp]
        public void SetUp()
        {
            rig = new GameObject("Rig", typeof(Animator));
            created.Add(rig);
            // 1m 빨강(뒤) 위에 0.5m 파랑(앞) - 목록 순서는 반대로 두어 깊이로 정렬되는지도 본다.
            front = AddPart("front", Color.blue, 0.5f, -0.01f);
            back = AddPart("back", Color.red, 1f, 0.01f);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created) Object.DestroyImmediate(o);
            created.Clear();
        }

        private SpriteRenderer AddPart(string name, Color color, float meters, float z)
        {
            var texture = new Texture2D(8, 8);
            var pixels = new Color[64];
            for (var i = 0; i < pixels.Length; i++) pixels[i] = color;
            texture.SetPixels(pixels);
            texture.Apply();
            var sprite = Sprite.Create(texture, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f), 8f / meters);
            created.Add(texture);
            created.Add(sprite);
            var part = new GameObject(name).AddComponent<SpriteRenderer>();
            part.transform.SetParent(rig.transform, false);
            part.transform.localPosition = new Vector3(0f, 0f, z);
            part.sprite = sprite;
            part.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Units/SpriteFlash.mat");
            return part;
        }

        private static Color CenterOf(Texture source)
        {
            var previous = RenderTexture.active;
            RenderTexture.active = (RenderTexture)source;
            var read = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            read.ReadPixels(new Rect(source.width / 2, source.height / 2, 1, 1), 0, 0);
            RenderTexture.active = previous;
            var color = read.GetPixel(0, 0);
            Object.DestroyImmediate(read);
            return color;
        }

        [Test]
        public void Capture_OverlappedParts_FrontCoversBack()
        {
            var composite = new PartsComposite(rig.transform, rig.GetComponentsInChildren<SpriteRenderer>(true));
            Assert.IsTrue(composite.Capture());
            var center = CenterOf(composite.Texture);
            composite.Release();

            Assert.AreEqual(1f, center.a, 0.01f);
            Assert.AreEqual(1f, center.b, 0.01f);
            Assert.AreEqual(0f, center.r, 0.01f, "뒤 파츠가 비치지 않는다");
        }

        [Test]
        public void Capture_AreaIgnoresRootFlipAndScale()
        {
            rig.transform.localScale = new Vector3(-2f, 2f, 2f);
            var composite = new PartsComposite(rig.transform, rig.GetComponentsInChildren<SpriteRenderer>(true));
            composite.Capture();
            composite.Release();

            Assert.AreEqual(1f, composite.Area.width, 0.05f, "루트 기준 크기 - 반전·배율은 놓는 쪽이 건다");
        }

        [Test]
        public void Capture_NoVisibleParts_ReturnsFalse()
        {
            front.enabled = back.enabled = false;
            Assert.IsFalse(new PartsComposite(rig.transform, rig.GetComponentsInChildren<SpriteRenderer>(true)).Capture());
        }

        [Test]
        public void Body_Fade_ShowsCompositeAndKeepsPartsOpaque()
        {
            var body = new PartsArtBody(rig);
            body.Freeze();
            body.Color = new Color(1f, 0.5f, 0.5f, 0.4f);

            var quad = rig.GetComponentInChildren<MeshRenderer>(true);
            Assert.IsTrue(quad.enabled);
            var block = new MaterialPropertyBlock();
            quad.GetPropertyBlock(block);
            Assert.AreEqual(0.4f, block.GetFloat("_Alpha"), 1e-5f);
            Assert.AreEqual(1f, back.color.a, "투명도는 합친 그림에만 건다");
            Assert.IsTrue(back.forceRenderingOff);
            Assert.AreEqual(0.4f, body.Color.a, 1e-5f);

            body.Color = Color.white;

            Assert.IsFalse(quad.enabled, "풀에서 다시 쓰면 파츠로 그린다");
            Assert.IsFalse(back.forceRenderingOff);
            body.Dispose();
        }

        [Test]
        public void Body_FlashEndsDuringFade_RecapturesWithoutFlash()
        {
            var body = new PartsArtBody(rig);
            body.Freeze();
            body.SetFlash(1f);
            body.Color = new Color(1f, 1f, 1f, 0.9f);
            body.SetFlash(0f);
            body.Color = new Color(1f, 1f, 1f, 0.8f);

            var block = new MaterialPropertyBlock();
            rig.GetComponentInChildren<MeshRenderer>(true).GetPropertyBlock(block);
            Assert.AreEqual(0f, CenterOf(block.GetTexture("_MainTex")).r, 0.01f, "피격 흰색이 굳어 남지 않는다");
            body.Dispose();
        }
    }
}
