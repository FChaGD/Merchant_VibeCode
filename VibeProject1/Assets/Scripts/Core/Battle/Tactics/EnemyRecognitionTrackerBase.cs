using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>
    /// 3개 EnemyRecognitionType 구현체가 공유하는 저장 골격 - 한 번 인식된 적은 계속 인식 상태를
    /// 유지한다(다시 못 보게 되는 경우가 없어 "인식 취소"는 다루지 않는다). 개별 판정 조건만
    /// ShouldRecognize로 하위 클래스가 다르게 구현한다. 반환 리스트는 매 틱
    /// 재사용한다 - 재할당을 피하기 위한 최적화 결정이다(Docs/설계/12번 §7 점검 이력).
    /// 적을 "아직 모름"과 "아는 적"으로 나눠 들고 모르는 적만 판정한다(Docs/설계/172번 §3) - 아군마다 매 틱 적 전원의 인식 여부를 다시 찾으면 비용이 인원의 제곱으로 는다.
    /// </summary>
    public abstract class EnemyRecognitionTrackerBase : IEnemyRecognitionTracker
    {
        private struct Pending
        {
            public IDamageable Enemy;
            public int Index;
            public float Elapsed;
        }

        private readonly bool usesPendingList = BattleOptimization.Recognition;
        private readonly HashSet<IDamageable> recognized = new();
        private readonly List<IDamageable> recognizedBuffer = new();

        // 적 목록의 순서(번호)를 함께 들고 있다 - 거리가 같은 적은 목록에서 앞선 쪽이 뽑히므로 순서가 달라지면 전투 결과가 달라진다.
        private readonly List<Pending> pending = new();
        private readonly List<int> recognizedIndices = new();
        private IReadOnlyList<IDamageable> source;
        private int sourceCount;
        // 공격받아 알게 된 적이 pending에 남아 있을 수 있음 - 다음 틱에 옮긴다.
        private bool hasNotified;

        private readonly Dictionary<IDamageable, float> elapsedSecondsByEnemy = new();

        public IReadOnlyList<IDamageable> TickAndGetRecognized(float deltaTime, IReadOnlyList<IDamageable> allEnemies, IActivityRadiusZone radiusZone)
        {
            if (!usesPendingList) return TickAll(deltaTime, allEnemies, radiusZone);

            CollectNewEnemies(allEnemies);
            RemoveDeadRecognized();

            var kept = 0;
            for (var i = 0; i < pending.Count; i++)
            {
                var entry = pending[i];
                if (!entry.Enemy.IsAlive) continue; // 죽거나 떠난 유닛은 돌아오지 않는다.
                if (!(hasNotified && recognized.Contains(entry.Enemy)))
                {
                    entry.Elapsed += deltaTime;
                    if (!ShouldRecognize(entry.Enemy, entry.Elapsed, radiusZone))
                    {
                        pending[kept++] = entry;
                        continue;
                    }
                    recognized.Add(entry.Enemy);
                }
                InsertRecognized(entry);
            }
            pending.RemoveRange(kept, pending.Count - kept);
            hasNotified = false;
            return recognizedBuffer;
        }

        public void NotifyAttackedBy(IBattleCombatant attacker)
        {
            if (recognized.Add(attacker)) hasNotified = true;
        }

        public IReadOnlyCollection<IDamageable> RecognizedSnapshot => recognized;

        protected abstract bool ShouldRecognize(IDamageable enemy, float elapsedSeconds, IActivityRadiusZone radiusZone);

        // 전투의 적 목록은 뒤에 더해지기만 한다(중간 합류). 다른 목록이 오면 처음부터 다시 나눈다 - 경과 시간은 적별로 이어간다.
        private void CollectNewEnemies(IReadOnlyList<IDamageable> allEnemies)
        {
            if (!ReferenceEquals(source, allEnemies) || allEnemies.Count < sourceCount)
            {
                foreach (var entry in pending) elapsedSecondsByEnemy[entry.Enemy] = entry.Elapsed;
                source = allEnemies;
                sourceCount = 0;
                pending.Clear();
                recognizedBuffer.Clear();
                recognizedIndices.Clear();
                hasNotified = recognized.Count > 0;
            }
            for (; sourceCount < allEnemies.Count; sourceCount++)
            {
                var enemy = allEnemies[sourceCount];
                elapsedSecondsByEnemy.TryGetValue(enemy, out var elapsed);
                pending.Add(new Pending { Enemy = enemy, Index = sourceCount, Elapsed = elapsed });
                if (recognized.Contains(enemy)) hasNotified = true;
            }
        }

        private void RemoveDeadRecognized()
        {
            var kept = 0;
            for (var i = 0; i < recognizedBuffer.Count; i++)
            {
                var enemy = recognizedBuffer[i];
                if (!enemy.IsAlive) continue;
                if (kept != i)
                {
                    recognizedBuffer[kept] = enemy;
                    recognizedIndices[kept] = recognizedIndices[i];
                }
                kept++;
            }
            if (kept == recognizedBuffer.Count) return;
            recognizedBuffer.RemoveRange(kept, recognizedBuffer.Count - kept);
            recognizedIndices.RemoveRange(kept, recognizedIndices.Count - kept);
        }

        private void InsertRecognized(Pending entry)
        {
            var at = recognizedIndices.Count;
            if (at > 0 && recognizedIndices[at - 1] > entry.Index) at = ~recognizedIndices.BinarySearch(entry.Index);
            recognizedIndices.Insert(at, entry.Index);
            recognizedBuffer.Insert(at, entry.Enemy);
        }

        // 기존 방식 - 대조용(BattleOptimization.Recognition). 매 틱 적 전원을 확인한다.
        private IReadOnlyList<IDamageable> TickAll(float deltaTime, IReadOnlyList<IDamageable> allEnemies, IActivityRadiusZone radiusZone)
        {
            recognizedBuffer.Clear();

            foreach (var enemy in allEnemies)
            {
                if (!enemy.IsAlive) continue;

                if (!recognized.Contains(enemy))
                {
                    elapsedSecondsByEnemy.TryGetValue(enemy, out var elapsed);
                    elapsed += deltaTime;
                    elapsedSecondsByEnemy[enemy] = elapsed;

                    if (ShouldRecognize(enemy, elapsed, radiusZone))
                    {
                        recognized.Add(enemy);
                    }
                }

                if (recognized.Contains(enemy))
                {
                    recognizedBuffer.Add(enemy);
                }
            }

            return recognizedBuffer;
        }
    }
}
