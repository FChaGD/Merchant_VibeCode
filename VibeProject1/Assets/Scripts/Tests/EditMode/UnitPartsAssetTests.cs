using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>
    /// 파츠 에셋 정합성(설계 153 §8) - 그림 방식을 바꿔도 전투 판정이 같아야 한다(§3.3). 어긋나도 그림은 정상으로 보여 화면으로는 알 수 없다.
    /// 실패하면 원본 묶음 JSON의 타격 시점·길이를 프레임 클립과 맞추고 Tools/Game/Art/Import Unit Parts를 다시 실행한다.
    /// </summary>
    public class UnitPartsAssetTests
    {
        // 파츠가 없는 종류는 검사할 것이 없다. 빈 케이스 목록은 실패로 보고되므로 종류별 케이스 대신 한 테스트에서 돈다(UnitAtlasAssetTests와 같음).
        private static List<UnitAnimatorLibrary.Entry> PartsEntries() =>
            AssetDatabase.LoadAssetAtPath<UnitAnimatorLibrary>("Assets/Art/Units/UnitAnimatorLibrary.asset").Entries
                .Where(e => e != null && e.PartsRig != null && e.Front != null).ToList();

        [Test]
        public void PartsAttack_HitAndLengthMatchFrames()
        {
            foreach (var entry in PartsEntries())
            {
                var frame = UnitAttackTimingReader.Read(entry.Front);
                Assert.IsNull(UnitAttackTimingReader.Describe(entry.UnitKind + " 파츠 공격", frame, UnitAttackTimingReader.Read(entry.Parts)));
            }
        }

        [Test]
        public void PartsIdle_LengthMatchesFrames()
        {
            foreach (var entry in PartsEntries())
                Assert.AreEqual(UnitAttackTimingReader.Read(entry.Front, UnitAnimatorNames.Idle).Duration,
                    UnitAttackTimingReader.Read(entry.Parts, UnitAnimatorNames.Idle).Duration, UnitAttackTimingReader.MismatchTolerance, entry.UnitKind);
        }

        // 전투는 정렬 순서로, 정비창은 깊이(z)로 앞뒤를 정한다 - 둘이 어긋나면 전투에서만 칼집이 얼굴 위로 나온다(2026-12-23).
        // 클립에 정렬 순서가 빠져도 같은 증상이라, 클립마다 모든 깊이 변화 시점에서 비교한다.
        [Test]
        public void PartsSortingOrder_MatchesDepthInPrefabAndClips()
        {
            foreach (var entry in PartsEntries())
            {
                var root = entry.PartsRig.transform;
                var renderers = entry.PartsRig.GetComponentsInChildren<SpriteRenderer>(true);
                foreach (var part in renderers)
                    Assert.AreEqual(OrderOf(root.InverseTransformPoint(part.transform.position).z), part.sortingOrder, $"{entry.UnitKind} 프리팹 {part.transform.parent.name}");

                foreach (var state in new[] { UnitAnimatorNames.Idle, UnitAnimatorNames.Walk, UnitAnimatorNames.Run, UnitAnimatorNames.Attack })
                {
                    var clip = entry.Parts[UnitAnimatorNames.PlaceholderClipName(state)];
                    foreach (var part in renderers)
                    {
                        var path = AnimationUtility.CalculateTransformPath(part.transform, root);
                        var depth = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalPosition.z"));
                        if (depth == null) continue;
                        var order = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(SpriteRenderer), "m_SortingOrder"));
                        Assert.IsNotNull(order, $"{entry.UnitKind} {state} {path}: 정렬 순서 없음");
                        foreach (var key in depth.keys)
                            Assert.AreEqual(OrderOf(key.value), Mathf.RoundToInt(order.Evaluate(key.time)), $"{entry.UnitKind} {state} {path} {key.time:0.000}초");
                    }
                }
            }
        }

        private static int OrderOf(float z) => Mathf.RoundToInt(-z * 10000f);

        [Test]
        public void PartsEntries_HaveControllerAndPrefab()
        {
            foreach (var entry in AssetDatabase.LoadAssetAtPath<UnitAnimatorLibrary>("Assets/Art/Units/UnitAnimatorLibrary.asset").Entries)
                Assert.AreEqual(entry.Parts != null, entry.PartsRig != null, entry.UnitKind + ": 파츠 Override와 프리팹은 짝으로 있어야 한다");
        }
    }
}
