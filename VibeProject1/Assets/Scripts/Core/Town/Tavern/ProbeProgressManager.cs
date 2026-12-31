using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    public interface IProbeProgressStore
    {
        /// <summary>없으면 새로 만든다.</summary>
        ProbeProgress Of(string personId, ProbeTopic topic, string keyword);
        void Clear(string personId, ProbeTopic topic, string keyword);
    }

    /// <summary>
    /// 정탐 진행 상태 보관(설계 177 §3) - 대화(상대·주제·키워드)마다 따로 둔다. 범용 대본은 여러 상대·키워드가 함께 쓰므로 정탐 Id가 아니라 이 셋으로 구분한다.
    /// 저장·불러오기 전이라 게임 실행 동안만 유지한다.
    /// </summary>
    public class ProbeProgressManager : MonoBehaviour, IProbeProgressStore, INewGameReset, IManagedComponent
    {
        private readonly Dictionary<(string, ProbeTopic, string), ProbeProgress> progress = new();

        public void RegisterSelf(IDependencyRegistrar registrar) => registrar.Register<IProbeProgressStore>(this);
        public void ResolveDependencies(IDependencyResolver registrar) { }

        public ProbeProgress Of(string personId, ProbeTopic topic, string keyword)
        {
            var key = Key(personId, topic, keyword);
            if (!progress.TryGetValue(key, out var found)) progress[key] = found = new ProbeProgress();
            return found;
        }

        public void Clear(string personId, ProbeTopic topic, string keyword) => progress.Remove(Key(personId, topic, keyword));

        public int NewGameResetOrder => NewGameResetOrders.Default;
        public void ResetForNewGame() => progress.Clear();

        private static (string, ProbeTopic, string) Key(string personId, ProbeTopic topic, string keyword) => (personId, topic, keyword ?? string.Empty);
    }
}
