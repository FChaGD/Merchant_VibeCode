using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>설계 123 §5.1 - 클립을 이름으로 찾고, 없는 이름·직업은 null로 돌려 소비자가 기존 표시로 대체할 수 있어야 한다.</summary>
    public class UnitSpriteAnimationSetTests
    {
        private static UnitSpriteClip Clip(string name, params float[] seconds) =>
            new UnitSpriteClip(name, new Sprite[seconds.Length], seconds, loop: true);

        [Test]
        public void Find_ReturnsClipByName()
        {
            var set = ScriptableObject.CreateInstance<UnitSpriteAnimationSet>();
            set.SetClips(new List<UnitSpriteClip> { Clip(UnitSpriteClipNames.Idle, 0.1f), Clip(UnitSpriteClipNames.Walk, 0.2f) });

            Assert.AreEqual(UnitSpriteClipNames.Walk, set.Find(UnitSpriteClipNames.Walk).Name);
            Object.DestroyImmediate(set);
        }

        [Test]
        public void Find_UnknownName_ReturnsNull()
        {
            var set = ScriptableObject.CreateInstance<UnitSpriteAnimationSet>();
            set.SetClips(new List<UnitSpriteClip> { Clip(UnitSpriteClipNames.Idle, 0.1f) });

            Assert.IsNull(set.Find("Attack"));
            Assert.IsNull(set.Find(null));
            Object.DestroyImmediate(set);
        }

        [Test]
        public void Library_Find_UnknownClass_ReturnsNull()
        {
            var set = ScriptableObject.CreateInstance<UnitSpriteAnimationSet>();
            var library = ScriptableObject.CreateInstance<UnitSpriteAnimationLibrary>();
            library.SetEntries(new List<UnitSpriteAnimationLibrary.Entry> { new UnitSpriteAnimationLibrary.Entry("Warrior", set) });

            Assert.AreSame(set, library.Find("Warrior"));
            Assert.IsNull(library.Find("Archer"));
            Assert.IsNull(library.Find(null));
            Object.DestroyImmediate(set);
            Object.DestroyImmediate(library);
        }

        [Test]
        public void TotalSeconds_SumsFrameSeconds()
        {
            Assert.AreEqual(0.6f, Clip(UnitSpriteClipNames.Idle, 0.1f, 0.2f, 0.3f).TotalSeconds, 1e-5f);
        }
    }
}
