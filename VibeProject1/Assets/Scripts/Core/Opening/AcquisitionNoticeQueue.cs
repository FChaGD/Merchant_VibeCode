using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>획득 안내 패널(설계 141 §5.5) - 좌측 상단에 페이드 인 → 유지 → 페이드 아웃. 여러 개면 위에서 아래로 쌓는다.</summary>
    public interface IAcquisitionNoticeView
    {
        bool IsAvailable { get; }
        void Show(string text);
    }

    /// <summary>
    /// 획득 안내 대기열(설계 141 §5.5) - 효과 결과 문구를 쌓아 두고 다음 대사가 시작될 때 띄운다(135 11·14·17행 "다음 대화 시작 시"). 대본이 끝나면 남은 것을 띄운다.
    /// 오프닝 무대가 줄마다 알린다(IDialogueLineObserver).
    /// </summary>
    public sealed class AcquisitionNoticeQueue : IDialogueLineObserver
    {
        private readonly IAcquisitionNoticeView view;
        private readonly List<string> pending = new();

        public AcquisitionNoticeQueue(IAcquisitionNoticeView view) => this.view = view;

        public void Add(string text)
        {
            if (!string.IsNullOrEmpty(text)) pending.Add(text);
        }

        public void OnLine(DialogueLineData line) => Flush();

        public void Flush()
        {
            if (pending.Count == 0) return;
            if (view != null && view.IsAvailable)
            {
                foreach (var text in pending) view.Show(text);
            }
            pending.Clear();
        }
    }
}
