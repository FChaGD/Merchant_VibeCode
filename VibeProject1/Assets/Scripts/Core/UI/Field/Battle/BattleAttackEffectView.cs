using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>근접 공격 궤적 하나를 띄워 달라는 요청(설계 155 §5.4) - 유닛 뷰가 찌르기 전에 그림 노드 값을 읽어 만든다(찌르기·이동과 무관하게 그 자리에 고정).</summary>
    public readonly struct AttackEffectRequest
    {
        public UnitAttackEffectArt Art { get; }
        // 그림 노드의 월드 위치·크기 - 이펙트 그림은 원본 공격 프레임과 같은 캔버스·PPU·피벗이라 같은 값으로 놓으면 원본 자리에 나온다.
        public Vector3 Position { get; }
        public float Scale { get; }
        // 이번 공격 그림이 좌우 반전됐는지(설계 127) - 이펙트 x 크기 부호를 뒤집는다(파츠 반전과 같은 방식).
        public bool Flipped { get; }
        public int SortingLayerId { get; }
        public int SortingOrder { get; }

        public AttackEffectRequest(UnitAttackEffectArt art, Vector3 position, float scale, bool flipped, int sortingLayerId, int sortingOrder)
        {
            Art = art;
            Position = position;
            Scale = scale;
            Flipped = flipped;
            SortingLayerId = sortingLayerId;
            SortingOrder = sortingOrder;
        }
    }

    /// <summary>
    /// 근접 공격 궤적 표시(설계 155 §5.5). 애니메이션 클립과 떼어 둔 이유: 궤적 크기·재생 시간을 동작과 따로 조정하고, 파츠 클립에 궤적 노드를 두지 않기 위해.
    /// 박자(장 번호·투명도)는 UnitAttackEffectPlayback이 정한다(파츠 미리보기 창과 공용). 진영 색을 곱하지 않는다(그림 유닛과 같음). BattleViewPresenter가 풀로 재사용한다.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class BattleAttackEffectView : MonoBehaviour
    {
        private SpriteRenderer spriteRenderer;
        private IReadOnlyList<Sprite> sprites;
        private float elapsed;
        private Action<BattleAttackEffectView> onFinished;

        public bool IsPlaying => sprites != null;

        public void Play(AttackEffectRequest request, Action<BattleAttackEffectView> onFinished)
        {
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            sprites = request.Art != null && request.Art.Sprites.Count > 0 ? request.Art.Sprites : null;
            this.onFinished = onFinished;
            elapsed = 0f;
            transform.position = request.Position;
            transform.rotation = Quaternion.identity;
            transform.localScale = new Vector3(request.Flipped ? -request.Scale : request.Scale, request.Scale, 1f);
            spriteRenderer.sortingLayerID = request.SortingLayerId;
            spriteRenderer.sortingOrder = request.SortingOrder;
            Advance(0f);
        }

        /// <summary>풀 반환 직전(전투 정리) - 재생을 멈추고 완료 콜백을 부르지 않는다.</summary>
        public void Stop()
        {
            sprites = null;
            onFinished = null;
        }

        private void LateUpdate()
        {
            if (IsPlaying) Advance(Time.deltaTime);
        }

        internal void Advance(float seconds)
        {
            if (sprites == null)
            {
                Finish();
                return;
            }
            elapsed += seconds;
            var (index, alpha) = UnitAttackEffectPlayback.Sample(sprites.Count, elapsed);
            if (index < 0)
            {
                Finish();
                return;
            }
            spriteRenderer.sprite = sprites[index];
            spriteRenderer.color = new Color(1f, 1f, 1f, alpha);
        }

        private void Finish()
        {
            var callback = onFinished;
            Stop();
            callback?.Invoke(this);
        }
    }
}
