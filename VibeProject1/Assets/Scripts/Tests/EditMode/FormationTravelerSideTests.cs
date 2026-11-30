using NUnit.Framework;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>설계 129 §5.4 - 정비창 이동 아이콘 걷기 방향: 현재 구간의 가로 방향, 세로 구간은 직전 방향 유지.</summary>
    public class FormationTravelerSideTests
    {
        // 오른쪽 → 아래 → 왼쪽 (UI 좌표, x 오른쪽 +)
        private static readonly Vector2[] Path = { new(0f, 0f), new(100f, 0f), new(100f, -100f), new(0f, -100f) };

        [Test]
        public void HorizontalSegments_FollowDirection()
        {
            Assert.AreEqual(UnitFacingSide.Right, FormationPathInterpolation.SideAt(Path, 0.1f, null, UnitFacingSide.Left));
            Assert.AreEqual(UnitFacingSide.Left, FormationPathInterpolation.SideAt(Path, 0.9f, null, UnitFacingSide.Right));
        }

        [Test]
        public void VerticalSegment_KeepsPrevious()
        {
            Assert.AreEqual(UnitFacingSide.Left, FormationPathInterpolation.SideAt(Path, 0.5f, null, UnitFacingSide.Left));
            Assert.AreEqual(UnitFacingSide.Right, FormationPathInterpolation.SideAt(Path, 0.5f, null, UnitFacingSide.Right));
        }

        [Test]
        public void FirstSegmentVertical_StartsRight()
        {
            var path = new[] { new Vector2(0f, 0f), new Vector2(0f, -100f) };
            Assert.AreEqual(UnitFacingSide.Right, FormationPathInterpolation.SideAt(path, 0.5f, null, UnitFacingSide.Right), "초기 방향 오른쪽 유지");
        }
    }
}
