using System.Collections.Generic;
using NUnit.Framework;

namespace Game.Core.Tests
{
    public class EncounterContentValidatorTests
    {
        [Test]
        public void Table_MissingNode_IsReported()
        {
            var events = new List<EventEntry> { new() { Id = "E1", YarnNode = "E1_Node" } };
            var dialogues = new List<DialogueEntry> { new() { Id = "D1", YarnNode = "Missing" } };
            var errors = EncounterContentValidator.ValidateTable(events, dialogues, n => n == "E1_Node");
            Assert.AreEqual(1, errors.Count);
            StringAssert.Contains("Missing", errors[0]);
        }

        [Test]
        public void Table_EventIdWithDashOrReserved_IsReported()
        {
            // 사건 Id `이벤트Id-MMDD-순번`이 겹치지 않게(설계 89 §5.2) - 구분자 `-`와 예약 접두(debug·event)는 이벤트 Id로 쓸 수 없다.
            var events = new List<EventEntry>
            {
                new() { Id = "E1", YarnNode = "N" },
                new() { Id = "E-2", YarnNode = "N" },
                new() { Id = "debug", YarnNode = "N" },
                new() { Id = "event", YarnNode = "N" },
            };
            var errors = EncounterContentValidator.ValidateTable(events, new List<DialogueEntry>(), _ => true);
            Assert.AreEqual(3, errors.Count);
            Assert.IsTrue(errors.Exists(e => e.Contains("'E-2'")));
            Assert.IsTrue(errors.Exists(e => e.Contains("'debug'")));
            Assert.IsTrue(errors.Exists(e => e.Contains("'event'")));
        }

        [Test]
        public void Scripts_VariableSpeaker_IsNotChecked()
        {
            // 공용 Placeholder 대사의 화자는 말을 건 대상(설계 145 §9) - 변수라 존재 검사에서 뺀다.
            var nodes = YarnSourceScanner.Scan(@"title: N
---
{$talk_target}: 할 말이 없네요. #right
===");
            CollectionAssert.IsEmpty(EncounterContentValidator.ValidateScripts(nodes, _ => false));
        }

        [Test]
        public void PlayerTalkCommands_CheckedInAllNodes_AndKnownInEventNodes()
        {
            var nodes = YarnSourceScanner.Scan(@"title: Talk
---
<<keyword_add k>>
<<keyword_add ghost>>
<<companion_join ifine>>
<<talk_confirm_add x d 0 replace>>
<<gauge_pulse>>
<<gauge_pulse 3>>
===
title: Ev
---
<<companion_join ifine>>
<<gauge_pulse>>
===");
            var rules = new PlayerTalkCommandRules { KeywordExists = id => id == "k", TargetExists = id => id == "x", ConfirmedSpeakerOf = id => id == "d" ? "x" : null, PersonExists = id => id == "ifine" };
            var errors = EncounterContentValidator.ValidatePlayerTalkCommands(nodes, rules);
            Assert.AreEqual(3, errors.Count, string.Join("\n", errors));
            Assert.IsTrue(errors.Exists(e => e.Contains("Talk:4")));
            Assert.IsTrue(errors.Exists(e => e.Contains("Talk:6")));
            Assert.IsTrue(errors.Exists(e => e.Contains("Talk:8")));

            var eventErrors = EncounterContentValidator.ValidateEventScripts(nodes, new Dictionary<string, EventPlace> { ["Ev"] = EventPlace.Trip }, new EventScriptRules());
            CollectionAssert.IsEmpty(eventErrors, string.Join("\n", eventErrors));
        }

        [Test]
        public void Scripts_UnknownSpeaker_AndTwoTimeouts()
        {
            var nodes = YarnSourceScanner.Scan(@"title: N
---
ghost: 누구?
-> 예
-> (무응답1) #timeout
-> (무응답2) #timeout
===");
            var errors = EncounterContentValidator.ValidateScripts(nodes, id => id != "ghost");
            Assert.IsTrue(errors.Exists(e => e.Contains("ghost")));
            Assert.IsTrue(errors.Exists(e => e.Contains("#timeout")));
        }

        [Test]
        public void Scripts_ValidNode_HasNoErrors()
        {
            // 선택지 앞 줄의 #ask는 선택 사항이다 - Yarn이 그 줄에 lastline을 자동으로 붙인다.
            var nodes = YarnSourceScanner.Scan(@"title: N
---
merc_a: 질문? #left
-> 예
    merc_a: 좋아.
-> 아니오
-> (무응답) #timeout
===");
            CollectionAssert.IsEmpty(EncounterContentValidator.ValidateScripts(nodes, _ => true));
        }

        [Test]
        public void Scripts_TimeoutCountedPerGroup()
        {
            var nodes = YarnSourceScanner.Scan(@"title: N
---
질문1?
-> 예
-> (무응답) #timeout
중간 줄.
질문2?
-> 아니오
-> (무응답) #timeout
===");
            CollectionAssert.IsEmpty(EncounterContentValidator.ValidateScripts(nodes, _ => true));
        }

        [Test]
        public void Scripts_SpeakerFirstLineNeedsSide()
        {
            var nodes = YarnSourceScanner.Scan(@"title: N
---
merc_a: 첫 대사
merc_a: 둘째 대사 #left
===");
            var errors = EncounterContentValidator.ValidateScripts(nodes, _ => true);
            Assert.AreEqual(1, errors.Count, string.Join("\n", errors));
            StringAssert.Contains("merc_a", errors[0]);
        }

        [Test]
        public void Scripts_TwoSpeakersOnSameSide_IsReported()
        {
            var nodes = YarnSourceScanner.Scan(@"title: N
---
merc_a: 하나 #left
merc_b: 둘 #left
서술 줄은 자리가 없다.
===");
            var errors = EncounterContentValidator.ValidateScripts(nodes, _ => true);
            Assert.AreEqual(1, errors.Count, string.Join("\n", errors));
            StringAssert.Contains("merc_b", errors[0]);
        }

        private static EventScriptRules Rules() => new()
        {
            ItemExists = id => id == "wheat",
            CharacterExists = id => id == "Escort01",
            WagonKindExists = id => id == "Wagon01",
            SpeakerExists = id => id == "bandit" || id == "Warrior01",
        };

        private static Dictionary<string, EventPlace> EventNodeAt(EventPlace place) => new() { ["E"] = place };

        private static List<string> ValidateEvent(string source)
            => EncounterContentValidator.ValidateEventScripts(YarnSourceScanner.Scan(source), EventNodeAt(EventPlace.Trip), Rules());

        // 장소별 명령(설계 109 §3.4). 조건 장소·휴식 제목은 표 한 행으로 아는 검사라 임포터가 막는다 - 판정 규칙은 EncounterConditionRegistryTests의 IsAllowedAt.
        private static List<string> ValidateAt(EventPlace place, string body)
            => EncounterContentValidator.ValidateEventScripts(YarnSourceScanner.Scan("title: E\n---\n" + body + "\n==="), EventNodeAt(place), Rules());

        [TestCase("<<battle>>")]
        [TestCase("<<delay 10>>")]
        [TestCase("<<difficulty 10 leg>>")]
        public void RestEvent_TripOnlyCommand_Error(string command)
        {
            var errors = ValidateAt(EventPlace.Rest, command);
            Assert.AreEqual(1, errors.Count, string.Join("\n", errors));
            StringAssert.Contains("휴식 이벤트에서 쓸 수 없다", errors[0]);
        }

        [Test]
        public void TripEvent_RestEnd_Error()
        {
            var errors = ValidateAt(EventPlace.Trip, "<<rest_end>>");
            Assert.AreEqual(1, errors.Count, string.Join("\n", errors));
            StringAssert.Contains("상행 이벤트에서 쓸 수 없다", errors[0]);
        }

        [Test] public void RestEvent_RestEnd_Ok() => CollectionAssert.IsEmpty(ValidateAt(EventPlace.Rest, "<<rest_end>>\n<<gold -10>>"));

        [TestCase("<<rest_log \"띄어 쓴 문구\">>", 0)]
        [TestCase("<<rest_log 띄어 쓴 문구>>", 1)]
        [TestCase("<<rest_log \"\">>", 1)]
        [TestCase("<<rest_log>>", 1)]
        public void RestEvent_RestLog_NeedsOneText(string command, int errors) => Assert.AreEqual(errors, ValidateAt(EventPlace.Rest, command).Count);

        [Test]
        public void Event_ValidScript_NoErrors()
        {
            var errors = ValidateEvent(@"title: E
---
bandit: 내라. #right
무리가 막는다. #choice #people:bandit,Warrior01
-> 낸다 <<if gold() >= 300>> #lock:300_Dr_필요
    <<gold -300>>
-> 거절
    <<battle>>
    <<goods_add wheat 2>>
    <<goods_remove random 1>>
    <<difficulty 10 days 3>>
    <<difficulty -5 leg>>
    <<delay -10>>
    <<join Escort01>>
===");
            CollectionAssert.IsEmpty(errors, string.Join("\n", errors));
        }

        [Test]
        public void Event_EverySpecCommand_AcceptedWithValidArgs()
        {
            var sample = new Dictionary<EventArgKind, string>
            {
                [EventArgKind.Int] = "-1", [EventArgKind.PositiveInt] = "1", [EventArgKind.Seconds] = "1.5",
                [EventArgKind.ItemId] = "wheat", [EventArgKind.ItemIdOrRandom] = "random", [EventArgKind.CharacterId] = "Escort01",
                [EventArgKind.DifficultyMode] = "leg", [EventArgKind.WagonKindId] = "Wagon01",
                [EventArgKind.Quiet] = "quiet", [EventArgKind.Bool] = "true", [EventArgKind.Text] = "\"띄어 쓴 문구\"",
            };
            // 명령마다 쓸 수 있는 장소가 다르므로(설계 109 §3.3) 장소별로 그 장소의 명령만 모아 검사한다.
            foreach (var place in new[] { EventPlace.Trip, EventPlace.Rest })
            {
                var lines = new System.Text.StringBuilder();
                foreach (var spec in EventCommandSpecs.Commands)
                {
                    if (spec.Places != EventCommandPlaces.Both && (spec.Places == EventCommandPlaces.Trip) != (place == EventPlace.Trip)) continue;
                    var args = new List<string>();
                    for (var i = 0; i < spec.MinArgs; i++) args.Add(sample[spec.Args[i]]);
                    lines.Append("<<").Append(spec.Name).Append(args.Count > 0 ? " " + string.Join(" ", args) : "").Append(">>\n");
                }
                var errors = ValidateAt(place, lines.ToString());
                CollectionAssert.IsEmpty(errors, place + "\n" + string.Join("\n", errors));
            }
        }

        [Test]
        public void Event_OptionsWithoutChoiceLine_Error()
        {
            var errors = ValidateEvent(@"title: E
---
bandit: 내라. #right
-> 낸다
-> 거절
===");
            Assert.AreEqual(1, errors.Count, string.Join("\n", errors));
            StringAssert.Contains("#choice", errors[0]);
        }

        [Test]
        public void Event_BadCommands_Errors()
        {
            var errors = ValidateEvent(@"title: E
---
<<gold>>
<<goods_add ghost 1>>
<<goods_remove wheat 0>>
<<difficulty 10 days>>
<<difficulty 10 sometimes>>
<<join ghost>>
<<explode>>
===");
            Assert.AreEqual(7, errors.Count, string.Join("\n", errors));
        }

        [Test]
        public void Event_UnknownPeople_Error()
        {
            var errors = ValidateEvent(@"title: E
---
설명. #choice #people:ghost
-> 가
===");
            Assert.AreEqual(1, errors.Count, string.Join("\n", errors));
        }

        [Test]
        public void NonEventNode_NotChecked()
        {
            var nodes = YarnSourceScanner.Scan("title: D\n---\n<<explode>>\n===");
            CollectionAssert.IsEmpty(EncounterContentValidator.ValidateEventScripts(nodes, EventNodeAt(EventPlace.Trip), Rules()));
        }
    }
}
