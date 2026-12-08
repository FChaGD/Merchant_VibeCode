namespace Game.Core
{
    /// <summary>획득 안내 문구를 넣는 쪽(설계 145 §5.2) - 지금 열린 씬의 대기열로 간다. 다음 대사가 시작될 때, 다음 대사가 없으면 대본이 끝난 뒤 뜬다.</summary>
    public interface IAcquisitionNoticeSink
    {
        void Add(string text);
    }

    /// <summary>씬이 자기 획득 안내 대기열을 연결·해제한다(오프닝·Field).</summary>
    public interface IAcquisitionNoticeBinder
    {
        void Bind(AcquisitionNoticeQueue queue);
        void Unbind(AcquisitionNoticeQueue queue);
    }

    /// <summary>대사 무대가 줄마다, 진행자가 대본 완료 때 알릴 대상 - 상행 대화·이벤트 진행자가 받는다.</summary>
    public interface IAcquisitionNoticeLineSignal : IDialogueLineObserver
    {
        /// <summary>대본이 끝까지 진행됐다 - 마지막 대사 뒤에 넣은 안내를 띄운다(오프닝 규칙과 같음). 중단된 대본은 부르지 않는다(남은 안내는 다음 대사에서 뜬다).</summary>
        void OnScriptCompleted();
    }

    /// <summary>
    /// 획득 안내 경로(설계 145 §5.2). 명령(합류 등)은 씬을 모르고 문구만 넣고, 줄 알림은 진행자가 무대마다 넘긴다 - 대기열은 씬 UI에 묶여 있어 Bootstrap 상주인
    /// 명령·진행자가 직접 쥐면 씬이 바뀔 때 끊긴 화면을 가리키게 된다. 연결된 대기열이 없으면 문구를 버린다(안내 패널이 없는 화면).
    /// </summary>
    public sealed class AcquisitionNoticeHub : IAcquisitionNoticeSink, IAcquisitionNoticeBinder, IAcquisitionNoticeLineSignal
    {
        private AcquisitionNoticeQueue queue;

        public void Bind(AcquisitionNoticeQueue newQueue) => queue = newQueue;

        public void Unbind(AcquisitionNoticeQueue leaving)
        {
            if (queue == leaving) queue = null;
        }

        public void Add(string text) => queue?.Add(text);

        public void OnLine(DialogueLineData line) => queue?.OnLine(line);

        public void OnScriptCompleted() => queue?.Flush();
    }
}
