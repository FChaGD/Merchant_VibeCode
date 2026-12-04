using System.Collections.Generic;
using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>획득 안내(설계 141 §5.5) - 효과 결과를 쌓았다가 다음 대사가 시작될 때 띄운다.</summary>
    public class AcquisitionNoticeQueueTests
    {
        private sealed class View : IAcquisitionNoticeView
        {
            public readonly List<string> Shown = new();
            public bool IsAvailable { get; set; } = true;
            public void Show(string text) => Shown.Add(text);
        }

        [Test]
        public void Results_ShownAtNextLine_InOrder()
        {
            var view = new View();
            var queue = new AcquisitionNoticeQueue(view);
            queue.Add("낡은 짐마차 획득");
            Assert.IsEmpty(view.Shown, "결과 시점에는 띄우지 않는다");
            queue.OnLine(default);
            CollectionAssert.AreEqual(new[] { "낡은 짐마차 획득" }, view.Shown);
            queue.OnLine(default);
            Assert.AreEqual(1, view.Shown.Count, "한 번만");
        }

        [Test]
        public void SeveralResults_ShownTogether()
        {
            var view = new View();
            var queue = new AcquisitionNoticeQueue(view);
            queue.Add("120 Dr 획득");
            queue.Add("배낭 획득");
            queue.OnLine(default);
            CollectionAssert.AreEqual(new[] { "120 Dr 획득", "배낭 획득" }, view.Shown);
        }

        [Test]
        public void Flush_ShowsRemaining_NoView_Drops()
        {
            var view = new View();
            var queue = new AcquisitionNoticeQueue(view);
            queue.Add("쪽지 획득");
            queue.Flush();
            CollectionAssert.AreEqual(new[] { "쪽지 획득" }, view.Shown, "대본 끝 - 남은 안내");
            view.IsAvailable = false;
            queue.Add("조형물 획득");
            queue.OnLine(default);
            Assert.AreEqual(1, view.Shown.Count);
        }
    }
}
