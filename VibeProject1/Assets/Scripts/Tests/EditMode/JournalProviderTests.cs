using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core.Tests
{
    /// <summary>정보·지식 탭의 신호 연결(설계 159 §5) - 이력·대화 상태·상단 명단 변경이 갱신으로 이어지고, 갱신이 메뉴 버튼 강조로 이어지는지.</summary>
    public class JournalProviderTests
    {
        private sealed class Roster : ICaravanRosterProvider
        {
            private readonly List<IFormationUnit> units = new();
            public event Action RosterChanged;
            public IReadOnlyList<IFormationUnit> GetRoster() => units;
            public void Add(string id)
            {
                units.Add(new PlaceholderMercenaryUnit(id, id, null, "Healer"));
                RosterChanged?.Invoke();
            }
            public void Remove(string id)
            {
                units.RemoveAll(u => u.Id == id);
                RosterChanged?.Invoke();
            }
        }

        private sealed class Resolver : IDependencyResolver
        {
            private readonly object[] services;
            public Resolver(params object[] services) => this.services = services;
            public T Resolve<T>() where T : class => throw new NotSupportedException();
            public bool TryResolve<T>(out T value) where T : class
            {
                value = services.OfType<T>().FirstOrDefault();
                return value != null;
            }
        }

        private readonly List<JournalTab> updates = new();
        private GameObject host;
        private JournalTableAsset asset;
        private EncounterHistoryStore history;
        private PlayerTalkState talk;
        private Roster roster;
        private JournalProvider provider;

        [SetUp]
        public void SetUp()
        {
            var table = new JournalTable();
            table.Categories.Add(new JournalCategoryRow { Id = "keyword", Tab = JournalTab.Info, Order = 1, Name = "키워드" });
            table.Categories.Add(new JournalCategoryRow { Id = "basic", Tab = JournalTab.Knowledge, Order = 1, Name = "기본 지식" });
            table.Entries.Add(new JournalEntryRow { Id = "move", Category = "basic", Order = 1 });
            table.Lines.Add(new JournalLineRow { Id = "m", Entry = "move", Kind = JournalLineKind.Title, Order = 1, Condition = "seen:A", Text = "이동" });
            asset = ScriptableObject.CreateInstance<JournalTableAsset>();
            asset.Replace(table);

            host = new GameObject("Journal");
            history = host.AddComponent<EncounterHistoryStore>();
            provider = host.AddComponent<JournalProvider>();
            Set(provider, ("table", asset));
            talk = new PlayerTalkState();
            roster = new Roster();
            provider.ResolveDependencies(new Resolver(history, talk, roster));
            updates.Clear();
            provider.Updated += updates.Add;
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(host);
            UnityEngine.Object.DestroyImmediate(asset);
        }

        private static void Set(UnityEngine.Object target, params (string Name, UnityEngine.Object Value)[] fields)
        {
            var so = new SerializedObject(target);
            foreach (var (name, value) in fields) so.FindProperty(name).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        [Test]
        public void HistoryAndTalkState_RaiseUpdate()
        {
            history.RecordCompleted("A");
            CollectionAssert.AreEqual(new[] { JournalTab.Knowledge }, updates);
            Assert.IsTrue(provider.HasUnseen(JournalTab.Knowledge));
            provider.MarkSeen("move");
            Assert.IsFalse(provider.HasUnseen(JournalTab.Knowledge));

            talk.SetCompanion("ifine", true);
            talk.AddKeyword("k", KeywordScope.Special, "ifine");
            CollectionAssert.AreEqual(new[] { JournalTab.Knowledge, JournalTab.Info }, updates);
        }

        [Test]
        public void KeywordHolderJoinsCrew_RaisesUpdate()
        {
            talk.AddKeyword("k", KeywordScope.Special, "ifine");
            Assert.IsEmpty(updates, "물어볼 상대가 없으면 보이지 않는다");
            roster.Add("ifine");
            CollectionAssert.AreEqual(new[] { JournalTab.Info }, updates);
            Assert.IsTrue(provider.IsUnseen("keyword:k"));
        }

        [Test]
        public void CrewBecomesCompanion_DoesNotRaiseAgain()
        {
            talk.AddKeyword("k", KeywordScope.Special, "ifine");
            roster.Add("ifine");
            provider.MarkSeen("keyword:k");
            updates.Clear();

            roster.Remove("ifine"); // 전환 순서: 명단에서 빠진 뒤 동행자가 된다(PartyMembership)
            talk.SetCompanion("ifine", true);
            Assert.IsEmpty(updates);
            Assert.IsFalse(provider.IsUnseen("keyword:k"));

            roster.Add("ifine");
            talk.SetCompanion("ifine", false);
            Assert.IsEmpty(updates, "동행자가 상단원이 될 때도 그대로인 키워드는 새 항목이 아니다");
        }

        [Test]
        public void Update_HighlightsMenuButton()
        {
            var ghost = new GameObject("Ghost", typeof(RectTransform), typeof(CanvasGroup));
            ghost.transform.SetParent(host.transform);
            ghost.SetActive(false);
            var highlight = host.AddComponent<MenuButtonHighlightView>();
            Set(highlight, ("ghost", ghost.GetComponent<RectTransform>()), ("ghostGroup", ghost.GetComponent<CanvasGroup>()));
            Button NewButton(string name)
            {
                var go = new GameObject(name, typeof(RectTransform));
                go.transform.SetParent(host.transform);
                return go.AddComponent<Button>();
            }
            var panel = host.AddComponent<MenuPanel>();
            Set(panel, ("highlight", highlight), ("menuButton", host.AddComponent<MenuButtonView>()), ("closeButton", NewButton("Close")), ("quitButton", NewButton("Quit")));
            panel.RegisterMenuUI(null, null, provider, provider);

            history.SetFlag("unrelated", true);
            Assert.IsFalse(ghost.activeSelf, "내용이 그대로면 강조하지 않는다");
            history.RecordCompleted("A");
            Assert.IsTrue(ghost.activeSelf);
            panel.ResetForNewGame();
            Assert.IsFalse(ghost.activeSelf);
        }
    }
}
