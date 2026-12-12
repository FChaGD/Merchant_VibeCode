using System;

namespace Game.Core
{
    /// <summary>Hub 배경 덮개의 현재 키를 읽고 즉시 바꾼다. null = 덮개 없음(원래 Hub 배경).</summary>
    public interface IHubBackdrop
    {
        string BackgroundKey { get; }
        void ShowBackground(string key);
    }

    /// <summary>
    /// 시설에 들어가 있는 동안의 배경(설계 149 §4.4) - 들어가면 시설 배경, 나오면 들어가기 직전 배경. 대본이 배경을 바꿔 놓은 채 끝나거나 이벤트 없이 드나들어도 마을 화면에 시설 배경이 남지 않는다.
    /// 되돌릴 배경은 시설 이벤트보다 먼저 기억한다 - 이벤트 대본이 배경을 바꾼 뒤면 마을 배경을 알 수 없다.
    /// 나가는 시점은 패널 닫힘이 아니라 "시설 화면 없음" 신호로 본다 - 숙소 → 휴식 진행 전환에도 숙소 패널은 닫힌다.
    /// </summary>
    public sealed class FacilityBackdrop : IDisposable
    {
        private readonly IHubBackdrop view;
        private readonly IUIVisibilitySignal visibility;
        private string insideKey;
        private string outsideKey;

        public FacilityBackdrop(IHubBackdrop view, IUIVisibilitySignal visibility)
        {
            this.view = view;
            this.visibility = visibility;
            visibility.ScreenOpenChanged += HandleScreenOpenChanged;
        }

        /// <summary>시설 버튼을 눌렀다(이벤트 시작 전).</summary>
        public void Enter(string facilityId)
        {
            if (insideKey != null) return;
            insideKey = KeyOf(facilityId);
            outsideKey = view.BackgroundKey;
        }

        /// <summary>시설 화면을 열었다. 화면이 실제로 열리지 않았으면(미등록) 배경을 두고 잊는다.</summary>
        public void ShowInside()
        {
            if (insideKey == null) return;
            if (visibility.IsScreenOpen) view.ShowBackground(insideKey);
            else Leave();
        }

        public void Dispose() => visibility.ScreenOpenChanged -= HandleScreenOpenChanged;

        private void HandleScreenOpenChanged(bool open)
        {
            if (!open && insideKey != null) Leave();
        }

        private void Leave()
        {
            insideKey = null;
            view.ShowBackground(outsideKey);
        }

        // 배경이 있는 시설만 바꾼다.
        private static string KeyOf(string facilityId) => facilityId == TownFacilityIds.Inn ? HubBackgroundKeys.Inn : null;
    }
}
