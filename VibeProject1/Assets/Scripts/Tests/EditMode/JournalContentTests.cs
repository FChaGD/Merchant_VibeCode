using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace Game.Core.Tests
{
    /// <summary>실제 Journal 표(기획 158 §4) - 조건이 가리키는 대화·키워드가 있는지, 첫 이동 순서대로 진행했을 때 기획대로 보이는지.</summary>
    public class JournalContentTests
    {
        private const string Opening = "Opening";
        private JournalTable table;
        private EncounterTableAsset encounters;
        private EncounterHistory history;

        [SetUp]
        public void SetUp()
        {
            var asset = AssetDatabase.LoadAssetAtPath<JournalTableAsset>(TableAssetPaths.JournalTable);
            Assert.IsNotNull(asset, "JournalTable 자산이 없다 - Tools > Game > Table > Import Journal.");
            table = asset.Table;
            encounters = AssetDatabase.LoadAssetAtPath<EncounterTableAsset>(TableAssetPaths.EncounterTable);
            history = new EncounterHistory();
        }

        // "분류/제목: 본문…" 형태로 펼친다.
        private List<string> Read(JournalTab tab)
        {
            var registry = EncounterConditionRegistry.CreateDefault();
            var context = EncounterConditionContextFactory.CreateGlobal(default, history);
            return JournalResolver.Resolve(table, tab, c => registry.EvaluateAll(EncounterConditionParser.Parse(c), context), Array.Empty<JournalKeyword>())
                .SelectMany(s => s.Entries.Select(e => $"{s.Name}/{e.Title}")).ToList();
        }

        private JournalEntry Ifine() => Entry(JournalTab.Info, "ifine");

        private JournalEntry Entry(JournalTab tab, string id)
        {
            var registry = EncounterConditionRegistry.CreateDefault();
            var context = EncounterConditionContextFactory.CreateGlobal(default, history);
            return JournalResolver.Resolve(table, tab, c => registry.EvaluateAll(EncounterConditionParser.Parse(c), context), Array.Empty<JournalKeyword>())
                .SelectMany(s => s.Entries).First(e => e.Id == id);
        }

        [Test]
        public void Table_IsValid() => Assert.DoesNotThrow(() => JournalTableValidator.Validate(table));

        [Test]
        public void SeenConditions_PointToExistingContent()
        {
            var ids = new HashSet<string>(encounters.Events.Select(e => e.Id).Concat(encounters.Dialogues.Select(d => d.Id))) { Opening };
            foreach (var line in table.Lines)
            {
                foreach (var c in EncounterConditionParser.Parse(line.Condition).Where(c => c.Key == EncounterConditionKeys.Seen)) Assert.That(ids, Does.Contain(c.Argument), line.Id);
            }
        }

        [Test]
        public void KeywordLines_MatchKeywords_AndTheirDialogues()
        {
            var lines = table.Lines.Where(l => l.Entry.StartsWith(JournalResolver.KeywordEntryPrefix)).ToList();
            // 물었을 때의 대화가 아직 없는 키워드('사명')는 들은 내용도 없다.
            var talkable = encounters.Keywords.Select(k => k.Id).Where(id => encounters.Dialogues.Any(d => d.Keyword == id));
            CollectionAssert.AreEquivalent(talkable, lines.Select(l => l.Entry.Substring(JournalResolver.KeywordEntryPrefix.Length)));
            foreach (var line in lines)
            {
                var dialogueId = EncounterConditionParser.Parse(line.Condition).Single().Argument;
                Assert.AreEqual(line.Entry, JournalResolver.KeywordEntryPrefix + encounters.Dialogues.First(d => d.Id == dialogueId).Keyword, line.Id);
            }
        }

        [Test]
        public void FirstTrip_RevealsEntriesInOrder()
        {
            history.RecordCompleted(Opening);
            Assert.IsEmpty(Read(JournalTab.Knowledge));
            history.RecordCompleted("S1_Move05");
            CollectionAssert.AreEqual(new[] { "기본 지식/이동" }, Read(JournalTab.Knowledge));
            Assert.IsEmpty(Read(JournalTab.Info));

            history.RecordCompleted("S1_Move35");
            history.SetFlag("met_ifine", true);
            CollectionAssert.AreEqual(new[] { "캐릭터/의문의 여자" }, Read(JournalTab.Info));
            Assert.That(Ifine().Flavor, Does.Not.Contain("해쳐선"), "기억 속 그 여자인지는 첫날 밤 전까지 알 수 없다(기획 158 §3.5)");
            history.RecordCompleted("S1_Ifine");
            CollectionAssert.AreEqual(new[] { "캐릭터/이피네" }, Read(JournalTab.Info));

            history.RecordCompleted("S1_Move90");
            history.RecordCompleted("S1_KwFirstVillage");
            history.RecordCompleted("S1_TalkRandom1");
            CollectionAssert.AreEqual(new[] { "기본 지식/이동", "기본 지식/습격", "기본 지식/대화" }, Read(JournalTab.Knowledge), "종족은 검문에서 처음 듣는다");
            Assert.IsEmpty(Ifine().Body);

            history.RecordCompleted("S1_Checkpoint");
            CollectionAssert.AreEqual(new[] { "기본 지식/이동", "기본 지식/습격", "기본 지식/대화", "기본 지식/검문", "상식/인간종", "상식/취혈종", "상식/용인족" }, Read(JournalTab.Knowledge));
            CollectionAssert.AreEqual(new[] { "캐릭터/이피네", "지역/현재 위치" }, Read(JournalTab.Info));
            Assert.AreEqual(1, Ifine().Body.Count);
            Assert.AreEqual(2, Entry(JournalTab.Info, "region_first").Body.Count, "들은 마을 이야기가 지역에 남는다");

            history.RecordCompleted("S3_VillageEnter");
            Assert.That(Read(JournalTab.Knowledge), Does.Contain("기본 지식/숙소"));
            Assert.AreEqual(2, Ifine().Body.Count);

            Assert.That(Read(JournalTab.Knowledge), Has.None.EqualTo("상식/Dr"));
            history.RecordCompleted("S3_InnBargain");
            Assert.That(Read(JournalTab.Knowledge), Does.Contain("상식/Dr"));
            history.RecordCompleted("S3_NightResolve");
            Assert.AreEqual(3, Ifine().Body.Count);

            history.SetFlag("region_known", true);
            Assert.AreEqual("아블린다", Entry(JournalTab.Info, "region_first").Title);
            Assert.AreEqual(2, Entry(JournalTab.Info, "region_first").Body.Count, "이름만 바뀌고 문단은 남는다");
            Assert.AreEqual(1, Entry(JournalTab.Info, "region_naidika").Body.Count);
        }

        [Test]
        public void UnheardTalks_LeaveNothing()
        {
            history.SetFlag("met_ifine", true);
            foreach (var id in new[] { "S1_Ifine", "S1_Move90", "S1_Checkpoint" }) history.RecordCompleted(id);
            Assert.AreEqual(1, Entry(JournalTab.Info, "region_first").Body.Count);
            Assert.IsEmpty(Ifine().Body);
        }

        [Test]
        public void KnowledgeTab_UnlocksAfterFirstMoveTalk()
        {
            var unlocks = AssetDatabase.LoadAssetAtPath<UnlockTableAsset>(TableAssetPaths.UnlockTable);
            Assert.AreEqual("seen:S1_Move05", unlocks.Rows.First(r => r.Key == UnlockKeys.MenuKnowledgeTab).Condition);
        }
    }
}
