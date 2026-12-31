using System.Collections.Generic;
using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>마을 이벤트 행·대본 규칙(설계 149 §3.1·§3.3·§4.1).</summary>
    public class TownEventMomentsTests
    {
        [TestCase(EventPlace.Town, "Enter", EventOccurrence.Fixed, EventRepeat.Once, true)]
        [TestCase(EventPlace.Town, "Facility:Inn", EventOccurrence.Fixed, EventRepeat.Once, true)]
        [TestCase(EventPlace.Town, "AfterRest", EventOccurrence.Fixed, EventRepeat.Once, true)]
        [TestCase(EventPlace.Town, "", EventOccurrence.Fixed, EventRepeat.Once, false)]
        [TestCase(EventPlace.Town, "Facility:Nowhere", EventOccurrence.Fixed, EventRepeat.Once, false)]
        [TestCase(EventPlace.Town, "Leave", EventOccurrence.Fixed, EventRepeat.Once, false)]
        [TestCase(EventPlace.Town, "Enter", EventOccurrence.Random, EventRepeat.Once, false)]
        [TestCase(EventPlace.Town, "Enter", EventOccurrence.Fixed, EventRepeat.PerTrip, false)]
        [TestCase(EventPlace.Rest, "", EventOccurrence.Random, EventRepeat.PerTrip, true)]
        [TestCase(EventPlace.Rest, "Enter", EventOccurrence.Fixed, EventRepeat.Once, false)]
        public void CheckRow(EventPlace place, string moment, EventOccurrence occurrence, EventRepeat repeat, bool ok)
            => Assert.AreEqual(ok, TownEventMoments.CheckRow(place, moment, occurrence, repeat) == null);

        [Test]
        public void FacilityMoment_MatchesInnId() => Assert.AreEqual("Facility:Inn", TownEventMoments.Facility(TownFacilityIds.Inn));

        [Test]
        public void TownConditions_AllowTown_BlockTripOnly()
        {
            Assert.IsTrue(EncounterConditionKeys.IsAllowedAt(EncounterConditionKeys.Town, EventPlace.Town));
            Assert.IsTrue(EncounterConditionKeys.IsAllowedAt(EncounterConditionKeys.Seen, EventPlace.Town));
            foreach (var key in new[] { EncounterConditionKeys.From, EncounterConditionKeys.To, EncounterConditionKeys.Road, EncounterConditionKeys.Progress, EncounterConditionKeys.Quest })
                Assert.IsFalse(EncounterConditionKeys.IsAllowedAt(key, EventPlace.Town), key);
            Assert.IsFalse(EncounterConditionKeys.IsAllowedAt(EncounterConditionKeys.Town, EventPlace.Trip));
        }

        private static List<string> Validate(string body, EventPlace place)
            => EncounterContentValidator.ValidateEventScripts(YarnSourceScanner.Scan("title: E\n---\n" + body + "\n==="), new Dictionary<string, EventPlace> { ["E"] = place }, new EventScriptRules());

        [TestCase(EventPlace.Opening, true)]
        [TestCase(EventPlace.Town, true)]
        [TestCase(EventPlace.Rest, true)]
        [TestCase(EventPlace.Trip, false)]
        [TestCase(EventPlace.Arrival, false)]
        public void StageEffects_OnlyWhereHubScreenExists(EventPlace place, bool ok)
            => Assert.AreEqual(ok, Validate("<<bg village>>\n<<fade out 4>>", place).Count == 0);

        [Test]
        public void UnknownBackgroundKey_Error()
        {
            var errors = Validate("<<bg vilage>>", EventPlace.Town);
            Assert.AreEqual(1, errors.Count);
            StringAssert.Contains("'vilage'", errors[0]);
        }

        [TestCase("<<battle>>")]
        [TestCase("<<delay 5>>")]
        [TestCase("<<rest_end>>")]
        public void TownScript_CommonCommandsOnly(string command) => Assert.AreEqual(1, Validate(command, EventPlace.Town).Count);

        [TestCase("<<bg inn>>\n<<fade in 4>>\n대사", true)]
        [TestCase("<<bg inn>>\n대사\n<<fade in 4>>", false)]
        [TestCase("<<fade out 4>>\n대사", false)]
        [TestCase("대사", false)]
        public void FacilityScript_NeedsFadeInBeforeFirstLine(string body, bool ok)
        {
            var nodes = YarnSourceScanner.Scan("title: E\n---\n" + body + "\n===");
            var events = new List<EventEntry> { new() { Id = "E", YarnNode = "E", Place = EventPlace.Town, Moment = "Facility:Inn" } };
            Assert.AreEqual(ok, EncounterContentValidator.ValidateTownEvents(events, nodes).Count == 0);
            events[0].Moment = TownEventMoments.AfterRest;
            Assert.AreEqual(ok, EncounterContentValidator.ValidateTownEvents(events, nodes).Count == 0);
            events[0].Moment = TownEventMoments.Enter;
            Assert.IsEmpty(EncounterContentValidator.ValidateTownEvents(events, nodes), "진입 이벤트는 장막 없이 시작한다");
        }
    }
}
