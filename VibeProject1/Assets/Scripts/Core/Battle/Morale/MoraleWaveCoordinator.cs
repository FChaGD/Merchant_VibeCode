using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 진영 하나의 사기 파동 전체를 관리한다(기획 08번 §7.3, 설계 14번 §6) - PartyMorale과 같은 자리,
    /// 진영별로 하나씩 만들어진다. 매 틱 각 파동을 팽창시키고, "이전 반지름~이번 반지름" 사이(=테두리가
    /// 스쳐 지나간 순간)에 들어온 같은 진영 유닛에게 델타를 전달한 뒤, 전장 반지름을 넘어선 파동은
    /// 제거한다. 화면에 표시되는 시각 효과가 아니라 순수 판정용 개념이다(기획 §14.5 무관).
    /// 진영마다 코디네이터를 따로 둬서 "상대 진영에는 영향 없음"을 매 틱 필터링 없이 구조 자체로
    /// 보장한다 - Update에 그 진영 유닛 목록만 넘기면 된다.
    /// </summary>
    public class MoraleWaveCoordinator
    {
        private readonly List<MoraleWave> waves = new();
        private readonly float fieldRadius;
        private readonly bool usesPositionArray = BattleOptimization.MoraleWave;
        // 이번 갱신의 살아 있는 유닛 - 파동마다 유닛 객체를 다시 읽지 않도록 위치만 모아 둔다(Docs/설계/172번 §4).
        private IBattleCombatant[] aliveUnits = new IBattleCombatant[0];
        private float[] aliveX = new float[0];
        private float[] aliveY = new float[0];

        public MoraleWaveCoordinator(float fieldRadius) => this.fieldRadius = fieldRadius;

        public void SpawnWave(Vector2 center, float delta) => waves.Add(new MoraleWave(center, delta));

        // 디버깅 전용(배틀 테스트 씬의 사기 파동 기즈모 시각화) - 판정 로직은 이 프로퍼티를 쓰지 않는다.
        // 삭제 시 이 프로퍼티만 지우면 된다(FrontlineCoordinator/SurroundCoordinator와 같은 자리).
        public IReadOnlyList<MoraleWave> ActiveWaves => waves;

        public void Update(float deltaTime, IReadOnlyList<IBattleCombatant> units)
        {
            if (!usesPositionArray)
            {
                UpdateAll(deltaTime, units);
                return;
            }
            if (waves.Count == 0) return;

            var count = CollectAlive(units);
            for (var i = waves.Count - 1; i >= 0; i--)
            {
                var previousRadius = waves[i].Radius;
                var expanded = waves[i].WithExpandedRadius(deltaTime);
                Deliver(expanded, previousRadius, count);

                if (expanded.Radius >= fieldRadius) waves.RemoveAt(i);
                else waves[i] = expanded;
            }
        }

        // 제곱 거리로 테두리 근처만 추리고, 추린 유닛은 기존과 같은 식으로 판정한다 - 경계의 반올림까지 같아야 전투 결과가 달라지지 않는다.
        private void Deliver(MoraleWave wave, float previousRadius, int count)
        {
            const float Margin = 0.01f;
            var inner = Mathf.Max(0f, previousRadius - Margin);
            var outer = wave.Radius + Margin;
            var innerSqr = inner * inner;
            var outerSqr = outer * outer;
            var centerX = wave.Center.x;
            var centerY = wave.Center.y;
            var xs = aliveX;
            var ys = aliveY;
            for (var i = 0; i < count; i++)
            {
                var x = xs[i] - centerX;
                var y = ys[i] - centerY;
                var sqr = x * x + y * y;
                if (sqr < innerSqr || sqr > outerSqr) continue;

                var unit = aliveUnits[i];
                if (!unit.IsAlive) continue;
                var distance = (unit.Position - wave.Center).magnitude;
                if (distance > previousRadius && distance <= wave.Radius) unit.ReceiveMoraleWave(wave.Delta);
            }
        }

        private int CollectAlive(IReadOnlyList<IBattleCombatant> units)
        {
            if (aliveUnits.Length < units.Count)
            {
                aliveUnits = new IBattleCombatant[units.Count];
                aliveX = new float[units.Count];
                aliveY = new float[units.Count];
            }
            var count = 0;
            for (var i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                if (!unit.IsAlive) continue;
                var position = unit.Position;
                aliveUnits[count] = unit;
                aliveX[count] = position.x;
                aliveY[count++] = position.y;
            }
            return count;
        }

        // 기존 방식 - 대조용(BattleOptimization.MoraleWave). 파동마다 전원의 거리를 잰다.
        private void UpdateAll(float deltaTime, IReadOnlyList<IBattleCombatant> units)
        {
            for (var i = waves.Count - 1; i >= 0; i--)
            {
                var previousRadius = waves[i].Radius;
                var expanded = waves[i].WithExpandedRadius(deltaTime);

                foreach (var unit in units)
                {
                    if (!unit.IsAlive) continue;
                    var distance = (unit.Position - expanded.Center).magnitude;
                    if (distance > previousRadius && distance <= expanded.Radius)
                    {
                        unit.ReceiveMoraleWave(expanded.Delta);
                    }
                }

                if (expanded.Radius >= fieldRadius) waves.RemoveAt(i);
                else waves[i] = expanded;
            }
        }
    }
}
