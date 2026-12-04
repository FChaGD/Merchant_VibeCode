using System;

namespace Game.Core
{
    /// <summary>
    /// 마차 지급(설계 141 §6) - 마차 종류 Id로 로스터에 1대 추가한다. 종류 이름 조회·추가는 함수로 받는다 - 로스터·카탈로그 계약 전체를 효과 명령에 묶지 않는다.
    /// </summary>
    public sealed class EventWagonGrants
    {
        private readonly Func<string, string> wagonNameOf;
        private readonly Func<string, bool> tryAdd;

        /// <param name="wagonNameOf">마차 종류 이름, 마차 종류가 아니면 null.</param>
        public EventWagonGrants(Func<string, string> wagonNameOf, Func<string, bool> tryAdd)
        {
            this.wagonNameOf = wagonNameOf;
            this.tryAdd = tryAdd;
        }

        public bool TryAdd(string kindId, out string name)
        {
            name = string.IsNullOrEmpty(kindId) ? null : wagonNameOf(kindId);
            return name != null && tryAdd(kindId);
        }
    }
}
