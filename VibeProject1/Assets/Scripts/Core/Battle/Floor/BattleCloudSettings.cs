using System;
using UnityEngine;

namespace Game.Core
{
    /// <summary>구름 그림자 조정 값(Docs/설계/169번 §7). 씬 연결을 늘리지 않으려고 풀 세트에 담아 쓴다.</summary>
    [Serializable]
    public sealed class BattleCloudSettings
    {
        [Tooltip("구름 덩어리 크기(m)")]
        [SerializeField, Min(2f)] private float size = 12f;
        [Tooltip("필드에서 그늘이 차지하는 비율")]
        [SerializeField, Range(0f, 0.8f)] private float cover = 0.3f;
        [Tooltip("그늘이 어두운 정도. 0이면 구름을 끈다.")]
        [SerializeField, Range(0f, 0.6f)] private float shade = 0.3f;
        [Tooltip("밝음과 어두움 사이 중간 단계의 폭. 0이면 두 단계로만 나뉜다")]
        [SerializeField, Range(0f, 0.4f)] private float midWidth = 0.1f;
        [Tooltip("구름이 흐르는 속도(m/초) - 풀 물결보다 느려야 바람과 구분된다")]
        [SerializeField, Min(0f)] private float speed = 1.5f;

        public float Size => Mathf.Max(2f, size);
        public float Shade => shade;
        public float Speed => speed;
        /// <summary>x보다 작으면 어두움, y보다 작으면 중간. 중간 단계의 절반을 덮는 비율에 넣는다.</summary>
        public Vector2 Cuts => new(cover - midWidth * 0.5f, cover + midWidth * 0.5f);
    }
}
