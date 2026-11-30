using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 투사체 하나의 표시(설계 128 §5.5). 판정 위치는 시뮬레이션 투사체가 갖고, 여기서는 매 프레임 그 위치를 따라 그리기만 한다.
    /// 화살 그림은 활 위치에서 나가는 것처럼 보이도록 발사 오프셋을 더하고 비행 진행률에 따라 0까지 줄인다 - 도착 순간 그림과 판정이 일치한다.
    /// 그림이 없는 원거리 유닛은 예전 도형(흰 사각형 × 진영 색)으로 같은 경로를 따라간다. BattleViewPresenter가 풀로 재사용한다.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class BattleProjectileView : MonoBehaviour
    {
        // 예전 가짜 투사체와 같은 크기(0.15 월드유닛).
        private const float PlaceholderSize = 0.15f;

        private SpriteRenderer spriteRenderer;
        private BattleProjectile projectile;
        private Vector3 launchOffset;
        private bool rotate;

        /// <param name="flipped">발사자의 이번 공격 그림이 좌우 반전됐는지(설계 127) - 활 위치 오프셋의 x를 뒤집는다.</param>
        public void Bind(BattleProjectile projectile, UnitProjectileArt art, bool flipped, bool isAlly)
        {
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            this.projectile = projectile;
            rotate = art != null;
            if (art != null)
            {
                spriteRenderer.sprite = art.Sprite;
                // 그림에는 진영 색을 곱하지 않는다(기획 122 5-1).
                spriteRenderer.color = Color.white;
                transform.localScale = Vector3.one;
                launchOffset = new Vector3(flipped ? -art.LaunchOffset.x : art.LaunchOffset.x, art.LaunchOffset.y, 0f);
            }
            else
            {
                spriteRenderer.sprite = BattlePlaceholderSprite.WhiteSquare;
                // 그림 없는 투사체(도형)도 유닛과 같은 진영 색을 쓴다.
                spriteRenderer.color = BattleFactionColors.Of(isAlly);
                transform.localScale = Vector3.one * PlaceholderSize;
                launchOffset = Vector3.zero;
                transform.rotation = Quaternion.identity;
            }
            // 투사체는 Y 정렬 대상이 아니라 항상 최상단(예전 가짜 투사체와 같음).
            spriteRenderer.sortingOrder = short.MaxValue;
            Sync();
        }

        /// <summary>풀 반환 직전 - 소멸한 투사체는 시스템이 재사용하므로 참조를 버린다.</summary>
        public void Unbind() => projectile = null;

        // 시뮬레이션은 규칙의 Update에서 갱신된다 - 그 뒤에 그려야 같은 프레임 위치를 쓴다.
        private void LateUpdate()
        {
            if (projectile != null) Sync();
        }

        private void Sync()
        {
            transform.position = BattleCharacterUnitView.ToWorld(projectile.Position) + launchOffset * (1f - projectile.Progress);
            if (rotate)
            {
                var direction = projectile.Direction;
                // 화살 그림은 촉이 오른쪽(회전 0).
                transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            }
        }
    }
}
