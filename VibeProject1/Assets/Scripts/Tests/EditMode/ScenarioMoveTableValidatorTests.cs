using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>시나리오 이동 테이블 검사(설계 138 §3) - 도시 존재·직접 도로·아이콘 키·시간.</summary>
    public class ScenarioMoveTableValidatorTests
    {
        private static readonly HashSet<int> Cities = new() { 1, 2, 3 };
        private static readonly HashSet<(int, int)> Roads = new() { (1, 3) };

        private static ScenarioMoveRow Row(int id = 1, int from = 1, int to = 3, float duration = 120f, string fromIcon = "CurrentLocation", string toIcon = "Unknown")
            => new() { Id = id, FromCityId = from, ToCityId = to, DurationSeconds = duration, FromIcon = fromIcon, ToIcon = toIcon };

        private static void Validate(params ScenarioMoveRow[] rows) => ScenarioMoveTableValidator.Validate(rows, Cities, Roads);

        [Test]
        public void Valid_Passes() => Assert.DoesNotThrow(() => Validate(Row(), Row(id: 2, duration: 0f, fromIcon: "", toIcon: "")));

        [Test]
        public void DuplicateId_Throws() => Assert.Throws<FormatException>(() => Validate(Row(), Row()));

        [Test]
        public void UnknownCity_Throws() => Assert.Throws<FormatException>(() => Validate(Row(to: 9)));

        [Test]
        public void NotDirectRoad_Throws() => Assert.Throws<FormatException>(() => Validate(Row(from: 1, to: 2)));

        [Test]
        public void ReversedRoad_Passes() => Assert.DoesNotThrow(() => Validate(Row(from: 3, to: 1)));

        [Test]
        public void UnknownIcon_Throws() => Assert.Throws<FormatException>(() => Validate(Row(toIcon: "Question")));

        [Test]
        public void NegativeDuration_Throws() => Assert.Throws<FormatException>(() => Validate(Row(duration: -1f)));

        [Test]
        public void ErrorsAreCollected()
        {
            var e = Assert.Throws<FormatException>(() => Validate(Row(to: 9, toIcon: "Question")));
            StringAssert.Contains("9", e.Message);
            StringAssert.Contains("Question", e.Message);
        }
    }
}
