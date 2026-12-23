using NUnit.Framework;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>정비창 파츠 복사의 좌표 변환(설계 153 §6.3) - 리그 m → 상자 px, 부모 회전, 뒤집힌 축.</summary>
    public class UnitPartsLayoutMathTests
    {
        [Test]
        public void ToBox_Identity_MapsMetersToBox()
        {
            var (position, rotation, scale) = UnitPartsLayoutMath.ToBox(Matrix4x4.Translate(new Vector3(0.25f, -0.5f, 0.3f)), 100f);
            Assert.AreEqual(new Vector2(25f, -50f), position);
            Assert.AreEqual(0f, rotation, 1e-4f);
            Assert.AreEqual(Vector2.one, scale);
        }

        [Test]
        public void ToBox_RotatedParent_KeepsAngleAndScale()
        {
            var matrix = Matrix4x4.TRS(new Vector3(0.1f, 0.2f, 0f), Quaternion.Euler(0f, 0f, 30f), Vector3.one)
                         * Matrix4x4.TRS(new Vector3(0.1f, 0f, 0f), Quaternion.Euler(0f, 0f, 15f), new Vector3(1.2f, 0.8f, 1f));
            var (position, rotation, scale) = UnitPartsLayoutMath.ToBox(matrix, 200f);
            var expected = (Vector2)(Matrix4x4.TRS(new Vector3(0.1f, 0.2f, 0f), Quaternion.Euler(0f, 0f, 30f), Vector3.one).MultiplyPoint(new Vector3(0.1f, 0f, 0f))) * 200f;
            Assert.AreEqual(expected.x, position.x, 1e-3f);
            Assert.AreEqual(expected.y, position.y, 1e-3f);
            Assert.AreEqual(45f, rotation, 1e-3f);
            Assert.AreEqual(1.2f, scale.x, 1e-4f);
            Assert.AreEqual(0.8f, scale.y, 1e-4f);
        }

        [Test]
        public void ToBox_NegativeScale_Flips()
        {
            var (_, rotation, scale) = UnitPartsLayoutMath.ToBox(Matrix4x4.Scale(new Vector3(-1f, 1f, 1f)), 100f);
            Assert.AreEqual(0f, rotation, 1e-4f);
            Assert.AreEqual(new Vector2(-1f, 1f), scale);
        }
    }
}
