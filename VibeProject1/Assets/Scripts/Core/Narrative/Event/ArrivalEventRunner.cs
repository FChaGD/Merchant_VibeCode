using System;

namespace Game.Core
{
    /// <summary>최종 도착 처리가 부르는 도착 이벤트 실행 창구(설계 139 §3.2). 시작하면 true, 끝나면 onDone 한 번. 고를 것이 없거나 시작 실패면 false(onDone 없음).</summary>
    public interface IArrivalEventRunner
    {
        bool TryRun(Action onDone);
    }

    /// <summary>
    /// 도착 이벤트 실행 규칙(설계 139 §3.2). 휴식 이벤트(설계 109)처럼 상행과 같은 이벤트 진행자를 장소 Arrival로 하나 더 둔다 - 상행 진행자의 5초 판정·계기 신호와
    /// 섞이지 않게. 고르기는 확정 이벤트 규칙(조건·횟수 이력·중요도 → 테이블 순서)을 휴식과 같은 선택기로 재사용한다.
    /// 이후 검문 시스템(116 E14)이 이 창구를 대체·확장한다. Unity를 모르는 순수 C# - Field 이벤트 조율기가 화면·프레임·모달 신호를 넘긴다.
    /// </summary>
    public sealed class ArrivalEventRunner : IArrivalEventRunner
    {
        private readonly EventEncounterSources sources;
        private readonly EventEncounterDirector director;
        private Action pending;

        public ArrivalEventRunner(EventEncounterSources sources)
        {
            this.sources = sources;
            sources.Place = EventPlace.Arrival;
            director = new EventEncounterDirector(sources);
            director.Finished += HandleFinished;
        }

        public bool IsRunning => pending != null || director.IsRunning;

        public void BindScreens(IEventEncounterScreens screens) => director.BindScreens(screens);

        public void Tick(float deltaSeconds) => director.Tick(deltaSeconds);

        public void SetModalOpen(bool open) => director.SetModalOpen(open);

        public bool TryRun(Action onDone)
        {
            if (IsRunning) return false;
            var entry = RestEventSelector.PickFixed(sources.Content.EventsAt(EventPlace.Arrival), sources.History, sources.Conditions, sources.Context());
            if (entry == null) return false;
            pending = onDone;
            if (director.TryBegin(entry)) return true;
            pending = null;
            return false;
        }

        public void Abort()
        {
            pending = null;
            director.Abort();
        }

        private void HandleFinished(EventFinish finish)
        {
            var callback = pending;
            pending = null;
            callback?.Invoke();
        }
    }
}
