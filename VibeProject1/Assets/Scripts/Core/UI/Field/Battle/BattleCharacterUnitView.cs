using System;
using System.Collections;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 기획 08번 문서 §11 Placeholder 사양 - 단색 사각형으로 BattleCharacterUnit 1기를 표현한다.
    /// 월드 오브젝트(SpriteRenderer) 기반이다(Docs/설계/13-2026-08-29-전투뷰_월드오브젝트_전환_아키텍처.md -
    /// UGUI Screen Space Overlay와 시뮬레이션 좌표계의 스케일 차이가 커서 Scene 뷰 디버그 도구 등이
    /// 화면 구석에 조그맣게 그려지는 문제로 전환됨). 이동은 매 프레임 Position을 그대로 따라가고,
    /// 공격/피격/사망/도주는 유닛이 발행하는 이벤트에 반응해서만 처리한다(폴링 없음).
    /// 풀에서 재사용된다(Docs/Refactor/2026-10-26_씬전용.md A-1·A-2) - 사망·도주 페이드가 끝나면 파괴하지 않고 onFinished로 반환을 알리고,
    /// 반환 전 Unbind가 구독·코루틴·연출 상태를 되돌린다. 다음 Bind가 색·크기를 새 유닛 기준으로 다시 쓴다.
    /// </summary>
    public class BattleCharacterUnitView : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer bodyRenderer;
        // 체력 게이지바(사용자 요청, BattleHealthGaugeView) - 본체와 같은 자식 계층에서 스케일을
        // 물려받으므로 이 뷰가 직접 위치/크기를 계산하지 않는다.
        [SerializeField] private BattleHealthGaugeView gaugeView;
        // 스프라이트 애니메이션 그림 전용 자식(설계 123 §5.4). 루트 렌더러에 그림을 넣으면 루트 크기(0.6m × 체력 비율)가 게이지와 함께
        // 곱해져 그림만 키울 수 없다 - 자식에 두고 크기를 보정한다. 그림 세트가 없는 유닛에서는 꺼 둔다.
        [SerializeField] private SpriteRenderer artRenderer;
        // 그림 자식의 Animator(설계 126 §5.3) - 캐릭터 Override Controller를 바인딩 때 끼운다. 공용 컨트롤러에 전이가 없어
        // 상태는 UnitAnimationStateTracker가 정하고 여기서는 재생 지시만 한다.
        [SerializeField] private Animator artAnimator;

        private const float HitFlashSeconds = 0.1f;
        // 사망/도주 페이드아웃 공통 소요시간 - 보간(Lerp)으로 2초에 걸쳐 알파를 낮춘다.
        private const float FadeOutSeconds = 2f;
        private const float DeathGrowScale = 1.1f;
        // 1차 UGUI 버전은 20px(CoordinateToPixelScale=40 기준)였다 - 0.5 월드유닛으로 환산.
        private const float LungeDistance = 0.5f;
        private const float LungeSeconds = 0.1f;
        private const float ProjectileSeconds = 0.15f;
        // 이 거리 이상이면 원거리(투사체)로 간주한다 - 기획 §12 사거리를 감안한 연출 전용 임계치라
        // 애초에 픽셀 변환과 무관한 시뮬레이션 좌표 값이었다(전환 영향 없음).
        private const float RangedVisualThreshold = 2.5f;
        // 기존 UGUI 버전의 24px(=0.6 월드유닛, CoordinateToPixelScale=40 기준) 체감 크기를 그대로 유지.
        private const float BaseBodySize = 0.6f;
        // Y좌표 기반 정렬(Docs/설계/13번 §6 B안) - 화면 아래쪽(Y가 작은) 유닛이 위에 그려지도록.
        private const int SortingOrderYScale = 100;
        // 그림 높이(설계 123 §3 - 판정 크기와 무관하게 그림만 1m) / 그림 위 끝과 게이지 사이 여백.
        private const float ArtHeightMeters = 1f;
        private const float GaugeGapAboveArt = 0.07f;
        private static readonly int FlashPropertyId = Shader.PropertyToID("_Flash");

        private static readonly Color AllyColor = new(0.3f, 0.5f, 1f, 1f);
        private static readonly Color EnemyColor = new(1f, 0.35f, 0.35f, 1f);
        private static readonly Color FlashColor = Color.white;
        // 사망 시점에 진영 색(파랑/빨강)을 덮어쓰는 색 - 도주와 시각적으로 구분하기 위한 것(§11).
        private static readonly Color DeathTintColor = new(0.75f, 0.05f, 0.05f, 1f);

        private IBattleCombatant unit;
        private Color baseColor;
        // 투사체 색은 그림 유닛(baseColor 흰색)이어도 진영 색을 유지한다.
        private Color factionColor;
        // 지금 본체를 그리는 렌더러 - 그림 세트가 있으면 artRenderer, 없으면 루트 bodyRenderer. 틴트·페이드·정렬은 이쪽에 적용한다.
        private SpriteRenderer activeRenderer;
        // 그림으로 표시 중인지 - 컨트롤러·그림 렌더러·Animator가 모두 있을 때만.
        private bool usesArt;
        // 바인딩 때 한 번 읽어 둔 공격 클립 길이(검진 #7과 같은 이유 - 공격마다 클립을 찾지 않는다). 0이면 공격 그림 생략.
        private float attackClipSeconds;
        private readonly UnitAnimationStateTracker animState = new();
        // 공격 방향(설계 127 §5.3) - 바인딩 때 한 번 확인해 둔 방향별 전용 공격 클립 유무와 기본 클립 그림 방향. 공격마다 Override를 훑지 않는다.
        private bool hasLeftAttack;
        private bool hasRightAttack;
        private UnitArtFacing attackFacing;
        private readonly MovementStateTracker movement = new();
        private MaterialPropertyBlock flashBlock;
        // 이 유닛이 원거리 공격을 할 때마다 재사용하는 투사체 - 매 발사마다 Destroy+Instantiate하지
        // 않는다(CLAUDE.md 최적화 규칙). transform이 아니라 transform.parent의 자식이다 - 뷰 자식이면 유닛 크기 스케일을
        // 물려받는다. 뷰가 풀에서 재사용되므로 투사체도 뷰마다 하나로 유지되고 쌓이지 않는다(FO-5).
        private SpriteRenderer projectileRenderer;
        private Action<BattleCharacterUnitView> onFinished;

        // 마지막 공격의 대상 방향과 그림 반전 여부 - 투사체(설계 128)가 발사 위치를 활 쪽에 맞출 때 읽는다.
        public UnitAttackSide LastAttackSide { get; private set; } = UnitAttackSide.Right;
        public bool LastAttackFlipped { get; private set; }

        private void Awake()
        {
            if (bodyRenderer == null) bodyRenderer = GetComponent<SpriteRenderer>();
        }

        /// <param name="onFinished">사망·도주 페이드가 끝났을 때 - 풀 반환. null이면 예전처럼 스스로 파괴한다.</param>
        public void Bind(IBattleCombatant unit, Action<BattleCharacterUnitView> onFinished)
        {
            if (bodyRenderer == null) bodyRenderer = GetComponent<SpriteRenderer>();
            this.unit = unit;
            this.onFinished = onFinished;
            // 적 진영 구분(기획 08번 §13.1) - unit.Icon이 있으면(약탈자/괴수/적대자 도형) 그대로 쓰고,
            // 없으면(아군, 아직 직업별 아이콘 미도입) 기존 단색 사각형으로 대체한다. 흰색 스프라이트라
            // 아래 진영 틴트가 그대로 곱해져 도형과 무관하게 색 구분은 유지된다(BattlePlaceholderSprite 참고).
            bodyRenderer.sprite = unit.Icon != null ? unit.Icon : BattlePlaceholderSprite.WhiteSquare;
            factionColor = unit.IsAlly ? AllyColor : EnemyColor;
            transform.position = ToWorld(unit.Position);
            // MaxHp를 크기 신호로 재사용 - 방패병(150) > 전사(100) > 궁수(70) 순서가 자연히 만들어진다(기획 §12).
            transform.localScale = Vector3.one * (BaseBodySize * Mathf.Clamp(unit.MaxHp / 100f, 0.7f, 1.5f));
            gaugeView?.Bind(unit);
            BindBodyVisual(unit);
            UpdateSortingOrder();

            unit.OnDamaged += HandleDamaged;
            unit.OnAttacked += HandleAttacked;
            unit.OnAttackStarted += HandleAttackStarted;
            unit.OnAttackCanceled += HandleAttackCanceled;
            unit.OnDied += HandleDied;
            unit.OnFled += HandleFled;
        }

        /// <summary>풀 반환 직전 - 유닛 이벤트 해제, 진행 중 연출(깜빡임·찌르기·투사체·페이드) 정지. 이후 늦게 오는 이벤트에 반응하지 않는다.</summary>
        public void Unbind()
        {
            if (unit != null)
            {
                unit.OnDamaged -= HandleDamaged;
                unit.OnAttacked -= HandleAttacked;
                unit.OnAttackStarted -= HandleAttackStarted;
                unit.OnAttackCanceled -= HandleAttackCanceled;
                unit.OnDied -= HandleDied;
                unit.OnFled -= HandleFled;
            }
            unit = null;
            onFinished = null;
            StopAllCoroutines();
            animState.Reset();
            FreezeArt();
            usesArt = false;
            attackClipSeconds = 0f;
            SetArtFlip(false);
            LastAttackSide = UnitAttackSide.Right;
            LastAttackFlipped = false;
            SetFlash(0f);
            if (artRenderer != null) artRenderer.enabled = false;
            gaugeView?.ResetVerticalOffset();
            if (projectileRenderer != null) projectileRenderer.gameObject.SetActive(false);
            gaugeView?.Unbind();
        }

        // 체력 게이지도 여기서 갱신한다 - 재생처럼 이벤트 없이 바뀌는 체력이 있어 매 프레임 확인하되, 게이지가 따로 Update를 갖지 않게 했다(FO-2).
        private void Update()
        {
            if (unit == null || !unit.IsAlive) return;
            transform.position = ToWorld(unit.Position);
            UpdateSortingOrder();
            gaugeView?.Tick();
            if (usesArt) TickAnimation();
        }

        // 컨트롤러가 있고 그림 렌더러·Animator가 프리팹에 있을 때만 그림으로 표시한다 - 옛 프리팹(그림 자식·Animator 없음)이면 기존 도형으로 대체.
        private void BindBodyVisual(IBattleCombatant unit)
        {
            var controller = unit.AnimatorController;
            var useArt = controller != null && artRenderer != null && artAnimator != null;
            usesArt = useArt;
            attackClipSeconds = useArt ? UnitAttackTimingReader.Read(controller).Duration : 0f;
            activeRenderer = useArt ? artRenderer : bodyRenderer;
            bodyRenderer.enabled = !useArt;
            if (artRenderer != null) artRenderer.enabled = useArt;
            // 그림 없는 유닛에 재사용되면 옛 컨트롤러를 든 채 속도 0으로 남아도 매 프레임 평가 비용이 든다 - 컴포넌트째 끈다.
            if (artAnimator != null) artAnimator.enabled = useArt;

            // 그림에는 진영 색을 곱하지 않는다(기획 122 5-1) - 곱하면 그림이 뭉개진다.
            baseColor = useArt ? Color.white : factionColor;
            activeRenderer.color = baseColor;

            if (!useArt)
            {
                gaugeView?.ResetVerticalOffset();
                return;
            }

            // 루트 크기(0.6m × 체력 비율)를 상쇄해 그림만 1m로 - 게이지는 루트 크기를 그대로 물려받는다.
            var rootScale = transform.localScale.x;
            artRenderer.transform.localScale = Vector3.one * (ArtHeightMeters / rootScale);
            gaugeView?.SetVerticalOffset((ArtHeightMeters * 0.5f + GaugeGapAboveArt) / rootScale);
            SetFlash(0f);
            movement.Reset(unit.Position);
            animState.Reset();
            hasLeftAttack = UnitAttackTimingReader.HasClip(controller, UnitAnimatorNames.AttackLeft);
            hasRightAttack = UnitAttackTimingReader.HasClip(controller, UnitAnimatorNames.AttackRight);
            attackFacing = unit.AttackArtFacing;
            artAnimator.runtimeAnimatorController = controller;
            artAnimator.speed = 1f;
            PlayState(UnitAnimState.Idle);
        }

        private void TickAnimation()
        {
            var changed = false;
            if (movement.Update(unit.Position, Time.deltaTime)) changed |= animState.SetMoving(movement.IsMoving);
            changed |= animState.Tick(Time.deltaTime);
            if (changed) PlayState(animState.Current);
        }

        // 피해는 타격 프레임 시점(OnAttacked)에 따로 온다 - 여기서는 그림만 재생한다. 공격 클립이 없는 세트·그림 없는 유닛은 무시.
        // 방향은 공격 시작 때 한 번 정하고 그 공격이 끝날 때까지 유지한다(설계 127 §3) - 재생 중 대상이 넘어가도 그림이 뒤집히지 않게.
        private void HandleAttackStarted(IDamageable target)
        {
            if (attackClipSeconds <= 0f) return;
            if (!animState.StartAttack(attackClipSeconds)) return;
            // 대상 없음(시험 가짜 유닛 등)은 오른쪽으로 본다 - 판정 규칙의 x 같음과 같은 쪽.
            LastAttackSide = target != null ? UnitAttackDirection.SideOf(unit.Position, target.Position) : UnitAttackSide.Right;
            var (clip, flip) = UnitAttackDirection.Choose(LastAttackSide, attackFacing, hasLeftAttack, hasRightAttack);
            LastAttackFlipped = flip;
            SetArtFlip(flip);
            artAnimator.Play(UnitAnimatorNames.HashOf(clip), 0, 0f);
        }

        // 공격 중 도주로 예비 동작이 취소되면(설계 125 §5.2) 공격 그림을 끊고 이동/대기 그림으로 바꾼다.
        private void HandleAttackCanceled()
        {
            if (usesArt && animState.CancelAttack()) PlayState(animState.Current);
        }

        // 대기·이동 재생 - 같은 상태여도 처음부터(이동↔대기 전환 때 동작 시작 포즈부터, 설계 123 §5.4와 같은 규칙).
        // 공격은 방향 선택이 필요해 HandleAttackStarted가 직접 재생한다. 대기·이동은 반전하지 않으므로 공격 끝·취소 뒤 여기서 반전을 푼다(설계 127 §3).
        private void PlayState(UnitAnimState state)
        {
            SetArtFlip(false);
            artAnimator.Play(state == UnitAnimState.Walk ? UnitAnimatorNames.WalkHash : UnitAnimatorNames.IdleHash, 0, 0f);
        }

        private void SetArtFlip(bool flip)
        {
            if (artRenderer != null) artRenderer.flipX = flip;
        }

        // 사망·도주 이탈·반환 때 현재 프레임에서 멈춘다(설계 124 - 사망은 현재 프레임 정지). Update가 IsAlive로 멈춰도 Animator는
        // 따로 돌아가므로 속도를 0으로 둔다 - 안 그러면 사망 틴트·페이드 중에 대기 동작이 계속 움직인다.
        private void FreezeArt()
        {
            if (artAnimator != null) artAnimator.speed = 0f;
        }

        private void SetFlash(float amount)
        {
            if (artRenderer == null) return;
            flashBlock ??= new MaterialPropertyBlock();
            artRenderer.GetPropertyBlock(flashBlock);
            flashBlock.SetFloat(FlashPropertyId, amount);
            artRenderer.SetPropertyBlock(flashBlock);
        }

        private void UpdateSortingOrder() => activeRenderer.sortingOrder = -Mathf.RoundToInt(transform.position.y * SortingOrderYScale);

        private static Vector3 ToWorld(Vector2 position) => new(position.x, position.y, 0f);

        // 피격마다 게이지도 갱신한다 - 마지막 일격은 HP 차감 뒤 사망해 Update가 더는 돌지 않으므로, 여기서 0을 반영해야 빈 게이지로 사라진다.
        private void HandleDamaged(float amount)
        {
            gaugeView?.Tick();
            StartCoroutine(FlashWhite());
        }

        private void HandleAttacked(IDamageable target)
        {
            var distance = Vector2.Distance(unit.Position, target.Position);
            if (distance < RangedVisualThreshold)
            {
                StartCoroutine(Lunge((target.Position - unit.Position).normalized));
            }
            else
            {
                StartCoroutine(FireProjectile(ToWorld(target.Position)));
            }
        }

        // 사망 처리 시점(HP 0 도달) 자체는 BattleCharacterUnit.TakeDamage에서 이 이벤트보다 먼저
        // 동기적으로 끝나 있다 - 여기서는 그 결과에 반응하는 순수 연출만 한다. 즉시 진영 색을 사망
        // 색으로 덮고 1.1배로 키운 뒤(§11), 페이드아웃하며 제거해 도주(HandleFled)와 구분한다.
        private void HandleDied()
        {
            FreezeArt();
            SetFlash(0f);
            activeRenderer.color = DeathTintColor;
            transform.localScale *= DeathGrowScale;
            StartCoroutine(FadeOutAndDestroy());
        }

        // 전장을 완전히 벗어난 시점(OnFled)에도 도주 방향으로 계속 이동하며 페이드아웃한다(§11) -
        // 타겟팅/생사 판정은 이미 이 시점 이전에 끝나 있으므로(IsAlive), 여기서부터는 시뮬레이션
        // Tick 없이 뷰가 마지막 도주 속도(FleeVelocity)를 그대로 이어받아 순수 연출로만 이동시킨다.
        // 이탈 시점부터 IsAlive가 false라 Update가 멈추고, 그림도 마지막 프레임에서 정지한 채 페이드한다(현행 유지, 설계 126 §5.3).
        private void HandleFled()
        {
            FreezeArt();
            StartCoroutine(FleeFadeOutAndDestroy(unit.FleeVelocity));
        }

        // 사망 연출(빨간 틴트)이 이미 시작됐다면 원래 색으로 되돌리지 않는다 - 킬링 블로우처럼
        // OnDamaged와 OnDied가 같은 프레임에 함께 발생하면, 이 지연 복원이 사망 틴트를 덮어써버린다.
        private IEnumerator FlashWhite() =>
            usesArt ? FlashArt() : BattleHitFlash.Run(bodyRenderer, FlashColor, baseColor, HitFlashSeconds, () => unit.IsAlive);

        // 그림에는 흰색을 곱해도 변화가 없어(흰색 = 원래 색) 셰이더 _Flash로 흰색을 덮는다(설계 123 §5.4). 사망 중에는 덮지 않는다.
        private IEnumerator FlashArt()
        {
            if (unit == null || !unit.IsAlive) yield break;
            SetFlash(1f);
            yield return new WaitForSeconds(HitFlashSeconds);
            SetFlash(0f);
        }

        private IEnumerator Lunge(Vector2 direction)
        {
            var origin = transform.position;
            var peak = origin + (Vector3)(direction * LungeDistance);
            var half = LungeSeconds * 0.5f;

            var t = 0f;
            while (t < half)
            {
                t += Time.deltaTime;
                transform.position = Vector3.Lerp(origin, peak, t / half);
                yield return null;
            }
            t = 0f;
            while (t < half)
            {
                t += Time.deltaTime;
                transform.position = Vector3.Lerp(peak, origin, t / half);
                yield return null;
            }
        }

        private IEnumerator FireProjectile(Vector3 targetWorldPosition)
        {
            if (projectileRenderer == null)
            {
                var projectileGo = new GameObject("Projectile", typeof(SpriteRenderer));
                projectileGo.transform.SetParent(transform.parent, true);
                projectileGo.layer = gameObject.layer;
                projectileRenderer = projectileGo.GetComponent<SpriteRenderer>();
                projectileRenderer.sprite = BattlePlaceholderSprite.WhiteSquare;
                projectileGo.transform.localScale = Vector3.one * 0.15f;
            }

            projectileRenderer.color = factionColor;
            projectileRenderer.sortingOrder = short.MaxValue; // 투사체는 정렬 대상이 아니라 항상 최상단.
            projectileRenderer.gameObject.SetActive(true);

            var origin = transform.position;
            var elapsed = 0f;
            while (elapsed < ProjectileSeconds)
            {
                elapsed += Time.deltaTime;
                projectileRenderer.transform.position = Vector3.Lerp(origin, targetWorldPosition, elapsed / ProjectileSeconds);
                yield return null;
            }
            projectileRenderer.gameObject.SetActive(false);
        }

        private void Finish()
        {
            if (onFinished != null) onFinished(this);
            else Destroy(gameObject);
        }

        private IEnumerator FadeOutAndDestroy()
        {
            var elapsed = 0f;
            var startColor = activeRenderer.color;
            while (elapsed < FadeOutSeconds)
            {
                elapsed += Time.deltaTime;
                var alpha = Mathf.Lerp(startColor.a, 0f, elapsed / FadeOutSeconds);
                activeRenderer.color = new Color(startColor.r, startColor.g, startColor.b, alpha);
                gaugeView?.SetAlpha(alpha);
                yield return null;
            }
            Finish();
        }

        // FadeOutAndDestroy와 거의 같지만, 도주는 정지 상태로 페이드아웃하지 않는다 - OnFled 이후에도
        // 마지막 도주 속도로 계속 이동한다(§11 "도주를 멈추지 않고"). 위치가 계속 바뀌므로 정렬 순서도
        // 함께 갱신한다.
        private IEnumerator FleeFadeOutAndDestroy(Vector2 velocity)
        {
            var elapsed = 0f;
            var startColor = activeRenderer.color;
            while (elapsed < FadeOutSeconds)
            {
                elapsed += Time.deltaTime;
                transform.position += (Vector3)(velocity * Time.deltaTime);
                UpdateSortingOrder();
                var alpha = Mathf.Lerp(startColor.a, 0f, elapsed / FadeOutSeconds);
                activeRenderer.color = new Color(startColor.r, startColor.g, startColor.b, alpha);
                gaugeView?.SetAlpha(alpha);
                yield return null;
            }
            Finish();
        }
    }
}
