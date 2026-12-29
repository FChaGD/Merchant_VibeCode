using System.Collections;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// Wagon/Facility 1기를 표현한다. 정비창 팔레트에서 이미 쓰고 있는 아이콘(마차=삼각형/시설=원형)을
    /// 그대로 재사용한다 - 배치할 때 본 모양과 전투에서 보는 모양이 일치하도록, 별도의 사각형
    /// Placeholder 도형을 새로 만들지 않는다. 아이콘이 없는 예외적 경우에만 단색 사각형으로 대체한다.
    /// 이동 없음(기획 §4), 파괴 연출만 있다. 월드 오브젝트(SpriteRenderer) 기반이다(Docs/설계/13번).
    /// 마차는 파괴돼도 잔해로 남아 길을 막고 표적이 될 수 있어(Docs/기획/시스템/77번 §4-8) 제거하지 않고 연두색으로 바꾼다 - 잔해 표적
    /// (BattleWagonWreck)은 별도 뷰 없이 이 뷰가 그대로 보여준다. 시설도 잔해로 남는다(기획 90번 §3-7) - 화물이 없어 표적은 되지 않는다.
    /// 풀에서 재사용된다(Docs/Refactor/2026-10-26_씬전용.md A-1) - 전투 시작 정리 때 반환된다.
    /// </summary>
    public class BattleProtectedUnitView : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer bodyRenderer;
        // 체력 게이지바(사용자 요청, BattleHealthGaugeView) - BattleCharacterUnitView와 같은 방식으로 재사용.
        [SerializeField] private BattleHealthGaugeView gaugeView;

        private const float HitFlashSeconds = 0.1f;
        private static readonly Color FallbackBodyColor = new(0.85f, 0.75f, 0.3f, 1f);
        private static readonly Color FlashColor = Color.white;
        private static readonly Color WreckColor = new(0.6f, 0.9f, 0.4f, 1f);

        private IDamageable unit;
        private Color baseColor;
        private IGroundShade groundShade;
        private Vector2 foot;
        private float shade;
        private BattleFootShadow footShadow;

        /// <summary>주변 풀을 누르는 범위. 잔해도 자리에 남으므로 파괴된 뒤에도 같다.</summary>
        public GrassPusher GrassPusher => new(transform.position, transform.localScale.x * 0.5f);

        /// <param name="groundShade">발밑 구름 그늘. null이면 항상 밝다.</param>
        public void Bind(IDamageable unit, IGroundShade groundShade = null)
        {
            if (bodyRenderer == null) bodyRenderer = GetComponent<SpriteRenderer>();
            this.unit = unit;
            this.groundShade = groundShade;
            shade = 0f;

            if (unit.Icon != null)
            {
                bodyRenderer.sprite = unit.Icon;
                baseColor = BattleFactionColors.Ally; // 흰 그림 대체 도형 × 진영 색(설계 130 §6.5) - 캐릭터와 같은 규칙
            }
            else
            {
                bodyRenderer.sprite = BattlePlaceholderSprite.WhiteSquare;
                baseColor = FallbackBodyColor; // 아이콘이 없는 예외적 경우에만 단색으로 대체
            }
            bodyRenderer.color = baseColor;

            transform.position = new Vector3(unit.Position.x, unit.Position.y, 0f); // 고정 배치, 이후 갱신 없음
            // 크기는 모델(BattleProtectedUnit.HalfSize)에서 읽는다 - 장애물 회피 반경과 같은 값이어야 한다(Docs/설계/72번 §3.1).
            // 대체 도형(128px, PPU 128)과 폴백 단색 사각형 모두 1 월드유닛이라 그대로 맞는다.
            var bodySize = unit is BattleProtectedUnit protectedUnit ? protectedUnit.HalfSize * 2f : ProtectedUnitTuning.BodySize;
            transform.localScale = Vector3.one * bodySize;
            // 고정 배치라 Update에서 매 프레임 갱신할 필요 없이 최초 1회만 계산한다.
            var byDepth = BattleOptimization.DepthSorting;
            var (order, z) = BattleSortingOrder.At(unit.Position.y - bodySize * 0.5f, byDepth);
            bodyRenderer.sortingOrder = order;
            transform.position = new Vector3(unit.Position.x, unit.Position.y, z);
            footShadow ??= new BattleFootShadow(transform);
            footShadow.Place(bodySize * 0.5f, bodySize);
            footShadow.SetBodyOrder(order, byDepth);
            footShadow.SetBodyAlpha(1f);
            foot = new Vector2(unit.Position.x, unit.Position.y - bodySize * 0.5f);
            Update();
            gaugeView?.Bind(unit);

            unit.OnDamaged += HandleDamaged;
            unit.OnDied += HandleDestroyed;
        }

        /// <summary>풀 반환 직전(Docs/Refactor/2026-10-26_씬전용.md A-2) - 유닛 이벤트 해제·깜빡임 정지. 잔해 색·게이지 알파는 다음 Bind가 되돌린다.</summary>
        public void Unbind()
        {
            if (unit != null)
            {
                unit.OnDamaged -= HandleDamaged;
                unit.OnDied -= HandleDestroyed;
            }
            unit = null;
            groundShade = null;
            StopAllCoroutines();
            gaugeView?.Unbind();
        }

        // 보호 대상은 재생이 없어 체력이 피격으로만 바뀐다 - 게이지를 매 프레임이 아니라 피격 때 갱신한다(FO-2).
        private void HandleDamaged(float amount)
        {
            gaugeView?.Tick();
            StartCoroutine(FlashWhite());
        }

        // 캐릭터와 달리 전용 셰이더가 없어 색에 곱한다. 피격 흰색일 때는 두었다가 깜빡임이 끝난 뒤 맞춘다.
        private void Update()
        {
            if (groundShade == null || bodyRenderer.color == FlashColor) return;
            var next = groundShade.ShadeAt(foot);
            if (next == shade) return;
            shade = next;
            bodyRenderer.color = Shaded(unit.IsAlive ? baseColor : WreckColor);
        }

        // 바닥·유닛 셰이더는 선형 공간에서 곱한다 - 같은 진하기로 보이게 맞춘다.
        private Color Shaded(Color color)
        {
            var linear = color.linear * (1f - shade);
            linear.a = color.a;
            return linear.gamma;
        }

        private void HandleDestroyed() => ShowWreck();

        // 복원 시점에 살아 있을 때만 원래 색으로 - 마지막 일격의 흰색 플래시가 잔해 색을 덮어쓰지 않게 한다.
        private IEnumerator FlashWhite() => BattleHitFlash.Run(bodyRenderer, FlashColor, Shaded(baseColor), HitFlashSeconds, () => unit.IsAlive);

        // 잔해는 체력이 없어 게이지를 숨긴다(설계 79번 §3.4). 뷰는 전투 정리(BattleViewPresenter) 때 다른 뷰와 함께 풀로 반환된다.
        private void ShowWreck()
        {
            bodyRenderer.color = Shaded(WreckColor);
            gaugeView?.SetAlpha(0f);
        }
    }
}
