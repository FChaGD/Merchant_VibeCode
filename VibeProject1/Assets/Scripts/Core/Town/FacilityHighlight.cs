namespace Game.Core
{
    /// <summary>
    /// 새로 열린 시설 버튼을 처음 볼 때 한 번만 강조하게 한다(148 70행, 설계 178 §5). 어느 시설인지는 해금 표가 정한다.
    /// 본 사실은 이벤트 이력에 남긴다 - 새 게임에서 다른 이력과 함께 지워지게(미니 대사창과 같은 방식).
    /// </summary>
    public sealed class FacilityHighlight
    {
        private const string HistoryPrefix = "Highlight:";

        private readonly IUnlockHighlightReader highlights;
        private readonly IEncounterHistoryReader history;
        private readonly IEncounterHistoryWriter historyWriter;

        public FacilityHighlight(IUnlockHighlightReader highlights, IEncounterHistoryReader history, IEncounterHistoryWriter historyWriter)
        {
            this.highlights = highlights;
            this.history = history;
            this.historyWriter = historyWriter;
        }

        /// <summary>지금 강조해야 하면 기록하고 true.</summary>
        public bool TryTake(string facilityId)
        {
            var key = UnlockKeys.Facility(facilityId);
            if (!highlights.IsHighlighted(key) || history.HasOccurred(HistoryPrefix + key)) return false;
            historyWriter.RecordCompleted(HistoryPrefix + key);
            return true;
        }
    }
}
