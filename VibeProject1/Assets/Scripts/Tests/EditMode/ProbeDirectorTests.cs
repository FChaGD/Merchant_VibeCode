using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>정탐 진행(설계 177 §4) - 끼어들기, 늦은 끝 알림, 도중 조작 거부.</summary>
    public class ProbeDirectorTests
    {
        private sealed class Runner : IDialogueScriptRunner
        {
            public readonly List<string> Played = new();
            public readonly List<Action<bool>> Callbacks = new();
            public string Missing;
            public bool IsRunning { get; private set; }
            public string Node => Played[^1];
            public bool HasNode(string node) => node != Missing;

            public bool TryRun(string node, IDialoguePresentationTarget target, Action<bool> onFinished)
            {
                if (IsRunning) return false;
                IsRunning = true;
                Played.Add(node);
                Callbacks.Add(onFinished);
                return true;
            }

            public void Stop()
            {
                if (!IsRunning) return;
                IsRunning = false;
                Callbacks[^1](false);
            }

            public void Complete()
            {
                IsRunning = false;
                Callbacks[^1](true);
            }
        }

        private sealed class View : IDialogueView
        {
            public void ShowLine(DialogueLineData line) { }
            public void SetVisibleLength(int length) { }
            public void SetTypingComplete(bool complete) { }
            public void ShowOptions(IReadOnlyList<DialogueOptionData> visibleOptions, Action<int> onChosen) { }
            public void SetOptionTimeRemaining(float fraction01) { }
            public void HideOptions() { }
            public void Hide() { }
        }

        private ProbeTable table;
        private ProbeProgress progress;
        private Runner runner;
        private ProbeDirector director;
        private List<ProbeOffer> handed;
        private bool handOverResult;
        private string failCode;
        private int finished;

        [SetUp]
        public void SetUp()
        {
            table = ProbeTestTable.Create();
            progress = new ProbeProgress();
            runner = new Runner();
            handed = new List<ProbeOffer>();
            handOverResult = true;
            failCode = null;
            finished = 0;
            director = new ProbeDirector(new ProbeDirectorSources
            {
                Runner = runner,
                HandOver = offer =>
                {
                    handed.Add(offer);
                    return handOverResult;
                },
                Fail = (code, _, _) => failCode = code,
            });
            director.BindPlayback(new DialoguePlaybackController(new View(), DialoguePlaybackOptions.Event));
            director.Finished += () => finished++;
        }

        private void Begin() => Assert.IsTrue(director.TryBegin(new ProbeSession(table, table.Probes[0], progress)));

        [Test]
        public void PlaysThroughStatements_AndRepeats()
        {
            Begin();
            for (var i = 0; i < 3; i++) runner.Complete();
            CollectionAssert.AreEqual(new[] { "a", "c", "sum1", "a" }, runner.Played);
        }

        [Test]
        public void Use_CutsIn_AppliesAtReactionEnd_AndReturnsToSameStatement()
        {
            ProbeTestTable.Reaction(table, ProbeAction.Money, "take", offer: "Dr", minAmount: 1, lower: 15, accept: true);
            Begin();
            runner.Complete();
            director.Use(ProbeAction.Money, ProbeOffer.Money(5));
            Assert.AreEqual("take", runner.Node);
            Assert.AreEqual(50, progress.Stats[0]);
            Assert.IsEmpty(handed);
            runner.Complete();
            Assert.AreEqual(35, progress.Stats[0]);
            Assert.AreEqual(5, handed[0].Amount);
            Assert.AreEqual("c", runner.Node);
        }

        [Test]
        public void Refused_KeepsOffer()
        {
            ProbeTestTable.Reaction(table, ProbeAction.Money, "no", lower: 5);
            Begin();
            director.Use(ProbeAction.Money, ProbeOffer.Item("ring"));
            runner.Complete();
            Assert.IsEmpty(handed);
            Assert.AreEqual(45, progress.Stats[0]);
        }

        [Test]
        public void HandOverFails_ChangesNothing()
        {
            ProbeTestTable.Reaction(table, ProbeAction.Money, "take", lower: 15, accept: true);
            handOverResult = false;
            Begin();
            director.Use(ProbeAction.Money, ProbeOffer.Item("ring"));
            runner.Complete();
            Assert.AreEqual(50, progress.Stats[0]);
            Assert.AreEqual("a", runner.Node);
        }

        [Test]
        public void ScriptCommands_DecideResult_WhenRowIsEmpty()
        {
            ProbeTestTable.Reaction(table, ProbeAction.Refute, "choose").HasLower = false;
            Begin();
            director.Use(ProbeAction.Refute, ProbeOffer.Item("ring"));
            director.LowerFromScript(12);
            director.AcceptFromScript();
            runner.Complete();
            Assert.AreEqual(38, progress.Stats[(int)ProbeStat.Belief]);
            Assert.AreEqual(1, handed.Count);
        }

        [Test]
        public void NoReactionRow_PlaysCommonNode_AndChangesNothing()
        {
            Begin();
            director.Use(ProbeAction.Pressure, ProbeOffer.Talk);
            Assert.AreEqual(ProbeDirector.NoReactionNode, runner.Node);
            runner.Complete();
            Assert.AreEqual(50, progress.Stats[1]);
        }

        [Test]
        public void DuringReactionRuleAndExit_EverythingIsRefused()
        {
            ProbeTestTable.Reaction(table, ProbeAction.Persuade, "react", lower: 30);
            ProbeTestTable.Rule(table, "next", ProbeRuleEffect.Next, "S2", "reward", ProbeStat.Will, 20);
            Begin();
            director.Use(ProbeAction.Persuade, ProbeOffer.Talk);
            AssertAllRefused("react");
            runner.Complete();
            AssertAllRefused("reward");
            runner.Complete();
            Assert.AreEqual("d", runner.Node);
            director.Interrupt();
            AssertAllRefused("exit");
            runner.Complete();
            Assert.IsFalse(director.IsRunning);
            Assert.AreEqual(1, finished);
        }

        private void AssertAllRefused(string node)
        {
            Assert.AreEqual(node, runner.Node);
            Assert.IsFalse(director.CanInterrupt);
            Assert.IsFalse(director.CanUse(ProbeAction.Money));
            director.Use(ProbeAction.Money, ProbeOffer.Talk);
            director.Back();
            director.Interrupt();
            Assert.AreEqual(node, runner.Node);
        }

        [Test]
        public void BlockedAction_IsRefused()
        {
            Begin();
            Assert.IsFalse(director.CanUse(ProbeAction.Deceive));
            Assert.IsTrue(director.CanUse(ProbeAction.Money));
        }

        [Test]
        public void LateFinishOfCutScript_IsIgnored()
        {
            Begin();
            var stale = runner.Callbacks[0];
            director.Use(ProbeAction.Pressure, ProbeOffer.Talk);
            stale(true);
            Assert.AreEqual(2, runner.Played.Count);
            Assert.AreEqual(ProbePhase.Reaction, director.Phase);
        }

        [Test]
        public void Back_ReplaysPreviousStatement()
        {
            Begin();
            Assert.IsFalse(director.CanGoBack);
            runner.Complete();
            director.Back();
            Assert.AreEqual("a", runner.Node);
        }

        [Test]
        public void RewardNode_PlaysOnlyOnce_AcrossReentry()
        {
            ProbeTestTable.Reaction(table, ProbeAction.Persuade, "react", lower: 30);
            ProbeTestTable.Rule(table, "next", ProbeRuleEffect.Next, "S2", "reward", ProbeStat.Will, 20);
            Begin();
            director.Use(ProbeAction.Persuade, ProbeOffer.Talk);
            runner.Complete();
            runner.Complete();
            director.Interrupt();
            runner.Complete();
            Begin();
            Assert.AreEqual("d", runner.Node);
            director.Use(ProbeAction.Persuade, ProbeOffer.Talk);
            runner.Complete();
            Assert.AreEqual(1, runner.Played.FindAll(n => n == "reward").Count);
        }

        [Test]
        public void MissingNodeStoppedOrStalledScript_Fails()
        {
            runner.Missing = "a";
            Begin();
            Assert.AreEqual(ProbeDirector.NodeMissingCode, failCode);
            Assert.AreEqual(0, finished);

            SetUp();
            Begin();
            runner.Stop();
            Assert.AreEqual(ProbeDirector.StoppedCode, failCode);

            SetUp();
            Begin();
            director.Tick(10f);
            Assert.IsNull(failCode, "오류가 없으면 멈춘 것이 아니다");
            director.NoteScriptError("x");
            director.Tick(10f);
            Assert.AreEqual(ProbeDirector.StalledCode, failCode);
        }

        [Test]
        public void Abort_FinishesWithoutExitNode()
        {
            Begin();
            director.Abort();
            CollectionAssert.AreEqual(new[] { "a" }, runner.Played);
            Assert.AreEqual(1, finished);
            Assert.IsNull(failCode);
        }
    }
}
