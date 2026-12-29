using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 이번 전투의 바람 방향 선택(Docs/설계/168번 §3). 무작위로 뽑아 기억하지 않고 바닥 배치에서 계산한다 - 배틀 테스트는 배치 화면과
    /// 전투 시작 때 바닥을 각각 깔아서, 깔 때마다 뽑으면 시작 버튼을 누르는 순간 바람이 바뀐다.
    /// </summary>
    public static class BattleGrassWind
    {
        /// <summary>같은 배치면 항상 같은 번호. count가 1 이상이어야 한다.</summary>
        public static int DirectionIndex(int seed, int originX, int originY, int count)
        {
            unchecked
            {
                return (int)(Hash(seed, originX, originY) % (uint)count);
            }
        }

        /// <summary>같은 배치면 항상 같은 0~1 값.</summary>
        public static float Fraction(int seed, int originX, int originY) => (Hash(seed, originX, originY) & 0xFFFF) / 65535f;

        private static uint Hash(int seed, int originX, int originY)
        {
            unchecked
            {
                var h = (uint)seed * 374761393u + (uint)originX * 668265263u + (uint)originY * 2246822519u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return h ^ (h >> 16);
            }
        }

        /// <summary>각도(도, 0 = 오른쪽, 90 = 위) → 화면 방향.</summary>
        public static Vector2 Direction(float degrees)
        {
            var radians = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
        }
    }
}
