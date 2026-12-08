using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>
    /// 첫 이동 이피네 대화 콘텐츠(기획 144 §12.3·§12.3-1, 설계 145 §8.4) - 실제 Encounter 테이블 자산과 FirstTrip.yarn으로 고르기 결과를 확인한다.
    /// 고르기 규칙 자체는 PlayerTalkSelectorTests가 맡고, 여기서는 행 조건·Keyword·RepeatOf 값과 부여·제거 명령 위치가 기획대로인지만 본다.
    /// </summary>
    public class FirstTripIfineTalkContentTests
    {
        private const string Ifine = "ifine";
        private static readonly string[] KeywordOrder = { "forest_reason", "lost_party", "first_village" };

        private sealed class Catalog : IKeywordCatalogReader
        {
            private readonly EncounterTableAsset table;
            public Catalog(EncounterTableAsset table) { this.table = table; }
            public IReadOnlyList<KeywordEntry> Keywords => table.Keywords;
            public bool TryGetKeyword(string id, out KeywordEntry entry)
            {
                entry = table.Keywords.FirstOrDefault(k => k.Id == id);
                return entry != null;
            }
        }

        private EncounterTableAsset table;
        private EncounterHistory history;
        private PlayerTalkState state;

        [SetUp]
        public void SetUp()
        {
            table = AssetDatabase.LoadAssetAtPath<EncounterTableAsset>(TableAssetPaths.EncounterTable);
            Assert.IsNotNull(table, "EncounterTable 자산이 없다 - Tools > Game > Table > Import Encounter.");
            history = new EncounterHistory();
            state = new PlayerTalkState();
            // 90% 대화(S1_Move90)가 끝난 직후 상태 - 동행 + 키워드 3건 부여.
            history.RecordCompleted("S1_Ifine");
            history.RecordCompleted("S1_Move90");
            state.SetCompanion(Ifine, true);
            foreach (var k in KeywordOrder) Assert.IsTrue(state.AddKeyword(k, KeywordScope.Special, Ifine), k);
        }

        private PlayerTalkPickInputs Inputs(float random01 = 0f) => new()
        {
            Dialogues = table.Dialogues,
            History = history,
            State = state,
            Conditions = EncounterConditionRegistry.CreateDefault(),
            Context = new EncounterConditionContext(default, false, 0, 0, 0, 0, 0f, history),
            Random01 = () => random01,
        };

        private static void Hear(EncounterHistory h, TalkPick pick)
        {
            foreach (var id in pick.RecordIds) h.RecordCompleted(id);
        }

        [Test]
        public void Keywords_AreSpecial_WithNames()
        {
            var catalog = new Catalog(table);
            var expected = new Dictionary<string, string> { ["forest_reason"] = "숲에 있던 이유", ["lost_party"] = "일행?", ["first_village"] = "마을" };
            foreach (var pair in expected)
            {
                Assert.IsTrue(catalog.TryGetKeyword(pair.Key, out var entry), pair.Key);
                Assert.AreEqual(KeywordScope.Special, entry.Scope, pair.Key);
                Assert.AreEqual(pair.Value, entry.Name, pair.Key);
            }
        }

        [Test]
        public void Topics_TalkThenKeywordsInGrantOrder()
        {
            var topics = PlayerTalkSelector.Topics(Ifine, state, new Catalog(table), history);
            CollectionAssert.AreEqual(new string[] { null, "forest_reason", "lost_party", "first_village" }, topics.Select(t => t.KeywordId).ToList());
            Assert.IsTrue(topics.All(t => !t.Heard));
        }

        [TestCase("forest_reason", "S1_KwForestReason", "S1_RepeatForestReason")]
        [TestCase("lost_party", "S1_KwLostParty", "S1_RepeatLostParty")]
        [TestCase("first_village", "S1_KwFirstVillage", "S1_RepeatFirstVillage")]
        public void Keyword_FirstReaction_ThenOwnRepeat(string keywordId, string reaction, string repeat)
        {
            var first = PlayerTalkSelector.PickKeyword(Ifine, keywordId, Inputs());
            Assert.AreEqual(reaction, first.Entry.Id);
            Hear(history, first);
            Assert.AreEqual(repeat, PlayerTalkSelector.PickKeyword(Ifine, keywordId, Inputs()).Entry.Id);
        }

        [Test]
        public void Talk_BothRandoms_ThenIfineRepeat()
        {
            var heard = new HashSet<string>();
            for (var i = 0; i < 2; i++)
            {
                var pick = PlayerTalkSelector.PickTalk(Ifine, Inputs());
                heard.Add(pick.Entry.Id);
                Hear(history, pick);
            }
            CollectionAssert.AreEquivalent(new[] { "S1_TalkRandom1", "S1_TalkRandom2" }, heard);
            Assert.AreEqual("S1_RepeatIfine", PlayerTalkSelector.PickTalk(Ifine, Inputs()).Entry.Id);
        }

        [Test]
        public void Talk_AfterCheckpoint_OnlyRandom2()
        {
            history.RecordCompleted("S1_Checkpoint");
            history.ResetTrip(); // 다음 상행 출발
            var pick = PlayerTalkSelector.PickTalk(Ifine, Inputs());
            Assert.AreEqual("S1_TalkRandom2", pick.Entry.Id);
            Hear(history, pick);
            Assert.AreEqual("S1_RepeatIfine", PlayerTalkSelector.PickTalk(Ifine, Inputs()).Entry.Id);
        }

        [Test]
        public void Script_GrantsAfterMove90_RemovesVillageAtCheckpointEnd()
        {
            var text = File.ReadAllText(Path.Combine(Application.dataPath, "Content/Dialogue/FirstTrip.yarn")).Replace("\r\n", "\n");
            var move90 = NodeBody(text, "S1_Move90");
            var lastLine = move90.LastIndexOf("ifine: 제가 답할 수 있는 내용이라면", System.StringComparison.Ordinal);
            var grants = KeywordOrder.Select(k => move90.IndexOf($"<<keyword_add {k} ifine>>", System.StringComparison.Ordinal)).ToList();
            Assert.IsTrue(grants.All(i => i > lastLine), "키워드 부여는 90% 대화의 마지막 대사 뒤");
            CollectionAssert.IsOrdered(grants, "부여 순서 = 주제 목록 순서");

            var checkpoint = NodeBody(text, "S1_Checkpoint");
            var removal = checkpoint.IndexOf("<<keyword_remove first_village ifine>>", System.StringComparison.Ordinal);
            Assert.Greater(removal, checkpoint.LastIndexOf("village_guard: 마을에서 문제 일으키지 말라고.", System.StringComparison.Ordinal), "마을 키워드 제거는 검문 대화 끝");
        }

        private static string NodeBody(string text, string title)
        {
            var start = text.IndexOf($"title: {title}\n", System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0, title);
            var end = text.IndexOf("\n===", start, System.StringComparison.Ordinal);
            return text.Substring(start, end - start);
        }
    }
}
