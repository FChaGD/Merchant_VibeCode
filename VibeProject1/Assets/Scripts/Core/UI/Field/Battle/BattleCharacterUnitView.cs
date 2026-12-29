using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 기획 08번 문서 §11 Placeholder 사양 - 단색 사각형으로 BattleCharacterUnit 1기를 표현한다.
    /// 월드 오브젝트(SpriteRenderer) 기반이다(Docs/설계/13-2026-08-29-전투뷰_월드오브젝트_전환_아키텍처.md -
    /// UGUI Screen Space Overlay와 시뮬레이션 좌표계의 스케일 차이가 커서 Scene 뷰 디버그 도구 등이
    /// 화면 구석에 조그맣게 그려지는 문제로 전환됨). 이동은 매 프레임 직전 틱과 현재 틱 위치 사이를
    /// 그리고(설계 162), 공격/피격/사망/도주는 유닛이 발행하는 이벤트에 반응해서만 처리한다(폴링 없음).
    /// 풀에서 재사용된다(Docs/Refactor/2026-10-26_씬전용.md A-1·A-2) - 사망·도주 페이드가 끝나면 파괴하지 않고 onFinished로 반환을 알리고,
    /// 반환 전 Unbind가 구독·코루틴·연출 상태를 되돌린다. 다음 Bind가 색·크기를 새 유닛 기준으로 다시 쓴다.
    /// 전투 규칙의 Update가 이번 프레임의 틱을 돌린 뒤에 그려야 해서 실행 순서를 뒤로 둔다.
    /// </summary>
    [DefaultExecutionOrder(100)]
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
        // 기존 UGUI 버전의 24px(=0.6 월드유닛, CoordinateToPixelScale=40 기준) 체감 크기를 그대로 유지.
        private const float BaseBodySize = 0.6f;
        // 그림 높이(설계 123 §3 - 판정 크기와 무관하게 그림만 1m) / 그림 위 끝과 게이지 사이 여백.
        private const float ArtHeightMeters = 1f;
        private const float GaugeGapAboveArt = 0.07f;
        // 발밑 그림자 가로 - 머리(약 0.7m)보다 넓어야 몸에 가려지지 않는다(Docs/설계/169번 §4).
        private const float FootShadowWidth = 0.9f;

        private static readonly Color FlashColor = Color.white;
        // 사망 시점에 진영 색(파랑/빨강)을 덮어쓰는 색 - 도주와 시각적으로 구분하기 위한 것(§11).
        private static readonly Color DeathTintColor = new(0.75f, 0.05f, 0.05f, 1f);

        private IBattleCombatant unit;
        private IBattleTickReader clock;
        // 화면에 그리는 위치 - 걷기·방향 판정도 이 값을 쓴다. 틱 위치를 쓰면 틱이 없는 프레임을 멈춘 것으로 본다(설계 162 §6.2).
        private Vector2 DrawnPosition => clock == null ? unit.Position : Vector2.Lerp(unit.PreviousPosition, unit.Position, clock.Alpha);
        private Color baseColor;
        // 투사체 색은 그림 유닛(baseColor 흰색)이어도 진영 색을 유지한다.
        private Color factionColor;
        // 지금 그림을 그리는 몸체(설계 153 §6.2) - 프레임이면 그림 자식, 파츠면 그 아래 붙인 파츠 인스턴스. 그림이 없으면 null(루트 bodyRenderer 도형).
        // 틴트·페이드·정렬·깜빡임은 그림이 있으면 몸체에, 없으면 bodyRenderer에 건다.
        private IUnitArtBody body;
        private FrameArtBody frameBody;
        // 파츠 인스턴스는 프리팹별로 보관해 재사용한다 - 뷰가 풀에서 다른 종류 유닛으로 재사용될 때마다 만들고 지우지 않게.
        private readonly Dictionary<GameObject, PartsArtBody> partsBodies = new();
        private bool usesArt => body != null;
        // 바인딩 때 한 번 읽어 둔 공격 클립 길이(검진 #7과 같은 이유 - 공격마다 클립을 찾지 않는다). 0이면 공격 그림 생략.
        private float attackClipSeconds;
        private readonly UnitAnimationStateTracker animState = new();
        // 방향별 재생(설계 127 §5.3, 129 §5.3) - 바인딩 때 한 번 확인해 둔 상태별 전용 클립 유무([상태] 인덱스 = UnitAnimState)와 기본 클립 그림 방향.
        // 재생마다 Override를 훑지 않는다.
        private static readonly int StateCount = Enum.GetValues(typeof(UnitAnimState)).Length;
        private readonly bool[] hasLeftClip = new bool[StateCount];
        private readonly bool[] hasRightClip = new bool[StateCount];
        // 걷기·달리기 기본 클립 유무 - 한쪽만 있는 종류는 다른 쪽으로 대체한다(설계 154).
        private bool hasWalkClip, hasRunClip;
        private UnitArtFacings artFacings;
        // 바라보는 방향 - 대기·걷기는 이 방향, 공격은 시작 때 대상 쪽으로 바꾼다.
        private readonly UnitFacingTracker facing = new();
        private Vector2 lastFacingPosition;
        // 지금 재생 중인 방향 칸 - 걷는 중 방향만 바뀌었을 때 같은 칸이면 반전만 바꾸고 다시 재생하지 않는다.
        private UnitDirectionalClip playingClip;
        private readonly MovementStateTracker movement = new();
        private Action<BattleCharacterUnitView> onFinished;

        // 마지막 공격의 대상 방향과 그림 반전 여부 - 투사체(설계 128)가 발사 위치를 활 쪽에 맞출 때 읽는다.
        public UnitFacingSide LastAttackSide { get; private set; } = UnitFacingSide.Right;
        public bool LastAttackFlipped { get; private set; }

        // 근접 공격 궤적 요청(설계 155 §5.4) - 전투 화면 관리자가 구독해 이펙트 뷰를 띄운다. Unbind가 구독을 모두 지운다(풀 재사용 때 이전 구독이 남지 않게).
        public event Action<AttackEffectRequest> OnAttackEffectRequested;
        // 몸 중심에서 발(그림 아래 끝)까지의 거리 - 앞뒤 순서를 발 기준으로 정한다(Docs/설계/165번 §5).
        private float footOffset;
        private bool sortsByDepth;
        // 카메라 거리 방식에서는 순서 값이 바뀌지 않는다 - 바인딩 뒤 한 번만 넣는다.
        private int? sortingOrder;
        private IGroundShade groundShade;
        private float appliedShade;
        private BattleFootShadow footShadow;

        private void Awake()
        {
            if (bodyRenderer == null) bodyRenderer = GetComponent<SpriteRenderer>();
        }

        /// <param name="onFinished">사망·도주 페이드가 끝났을 때 - 풀 반환. null이면 예전처럼 스스로 파괴한다.</param>
        /// <param name="clock">이번 전투의 틱 진행. null이면 보간 없이 현재 위치를 그린다.</param>
        /// <param name="groundShade">발밑 구름 그늘. null이면 항상 밝다.</param>
        public void Bind(IBattleCombatant unit, Action<BattleCharacterUnitView> onFinished, IBattleTickReader clock = null, IGroundShade groundShade = null)
        {
            if (bodyRenderer == null) bodyRenderer = GetComponent<SpriteRenderer>();
            this.unit = unit;
            this.clock = clock;
            this.groundShade = groundShade;
            this.onFinished = onFinished;
            sortsByDepth = BattleOptimization.DepthSorting;
            // unit.Icon = 유닛 시각 정의의 그림 대체 도형(설계 130 - 직업·적 타입별 흰 도형). 없으면(라이브러리 미배선) 단색 사각형.
            // 흰색 스프라이트라 아래 진영 틴트가 그대로 곱해져 도형과 무관하게 색 구분은 유지된다. 그림이 있으면 BindBodyVisual이 몸을 숨긴다.
            bodyRenderer.sprite = unit.Icon != null ? unit.Icon : BattlePlaceholderSprite.WhiteSquare;
            factionColor = BattleFactionColors.Of(unit.IsAlly);
            transform.position = ToWorld(unit.Position);
            // MaxHp를 크기 신호로 재사용 - 방패병(150) > 전사(100) > 궁수(70) 순서가 자연히 만들어진다(기획 §12).
            transform.localScale = Vector3.one * (BaseBodySize * Mathf.Clamp(unit.MaxHp / 100f, 0.7f, 1.5f));
            gaugeView?.Bind(unit);
            BindBodyVisual(unit);
            sortingOrder = null;
            UpdateSortingOrder();
            UpdateShade();

            unit.OnDamaged += HandleDamaged;
            unit.OnAttacked += HandleAttacked;
            unit.OnAttackStarted += HandleAttackStarted;
            unit.OnAttackCanceled += HandleAttackCanceled;
            unit.OnDied += HandleDied;
            unit.OnFled += HandleFled;
        }

        /// <summary>이 파츠 그림을 이미 만들어 두었는지 - 풀이 이런 뷰를 먼저 골라 같은 그림을 두 번 만들지 않게 한다.</summary>
        public bool HasRig(GameObject rig) => partsBodies.ContainsKey(rig);

        /// <summary>첫 전투가 끊기지 않게 파츠 그림을 미리 만든다(Docs/설계/172번 §8). 바인딩하지 않은 뷰에만 쓴다.</summary>
        public void Prewarm(GameObject rig)
        {
            if (rig == null || artRenderer == null || artAnimator == null || partsBodies.ContainsKey(rig)) return;
            PartsBodyOf(rig).Hide();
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
            clock = null;
            groundShade = null;
            onFinished = null;
            OnAttackEffectRequested = null;
            StopAllCoroutines();
            animState.Reset();
            FreezeArt();
            attackClipSeconds = 0f;
            SetArtFlip(false);
            LastAttackSide = UnitFacingSide.Right;
            LastAttackFlipped = false;
            SetFlash(0f);
            SetShade(0f);
            body?.Hide();
            body = null;
            gaugeView?.ResetVerticalOffset();
            gaugeView?.Unbind();
        }

        // 체력 게이지도 여기서 갱신한다 - 재생처럼 이벤트 없이 바뀌는 체력이 있어 매 프레임 확인하되, 게이지가 따로 Update를 갖지 않게 했다(FO-2).
        private void Update()
        {
            if (unit == null || !unit.IsAlive) return;
            MoveTo(DrawnPosition);
            UpdateSortingOrder();
            UpdateShade();
            gaugeView?.Tick();
            if (usesArt) TickAnimation();
        }

        // 컨트롤러가 있고 그림 자식(렌더러·Animator)이 프리팹에 있을 때만 그림으로 표시한다 - 옛 프리팹(그림 자식·Animator 없음)이면 기존 도형으로 대체.
        // 파츠 프리팹이 있으면 파츠 몸체, 없으면 프레임 몸체(설계 153 §6.2). 고르지 않은 몸체는 모두 끈다(풀 재사용 시 이전 그림이 남지 않게).
        private void BindBodyVisual(IBattleCombatant unit)
        {
            var controller = unit.Art.Controller;
            body = SelectBody(controller, unit.Art.Rig);
            var useArt = body != null;
            attackClipSeconds = useArt ? UnitAttackTimingReader.Read(controller).Duration : 0f;
            bodyRenderer.enabled = !useArt;

            // 그림에는 진영 색을 곱하지 않는다(기획 122 5-1) - 곱하면 그림이 뭉개진다.
            baseColor = useArt ? Color.white : factionColor;
            footOffset = (useArt ? ArtHeightMeters : transform.localScale.y) * 0.5f;
            footShadow ??= new BattleFootShadow(transform);
            footShadow.Place(footOffset, FootShadowWidth);
            BodyColor = baseColor;

            if (!useArt)
            {
                gaugeView?.ResetVerticalOffset();
                return;
            }

            // 루트 크기(0.6m × 체력 비율)를 상쇄해 그림만 1m로 - 게이지는 루트 크기를 그대로 물려받는다. 파츠 인스턴스도 이 노드 아래라 같이 맞춰진다.
            var rootScale = transform.localScale.x;
            artRenderer.transform.localScale = Vector3.one * (ArtHeightMeters / rootScale);
            gaugeView?.SetVerticalOffset((ArtHeightMeters * 0.5f + GaugeGapAboveArt) / rootScale);
            SetFlash(0f);
            movement.Reset(unit.Position);
            animState.Reset();
            facing.Reset();
            lastFacingPosition = unit.Position;
            foreach (UnitAnimState state in Enum.GetValues(typeof(UnitAnimState)))
            {
                hasLeftClip[(int)state] = UnitAttackTimingReader.HasClip(controller, UnitAnimatorNames.StateOf(state, UnitDirectionalClip.Left));
                hasRightClip[(int)state] = UnitAttackTimingReader.HasClip(controller, UnitAnimatorNames.StateOf(state, UnitDirectionalClip.Right));
            }
            hasWalkClip = UnitAttackTimingReader.HasClip(controller, UnitAnimatorNames.Walk);
            hasRunClip = UnitAttackTimingReader.HasClip(controller, UnitAnimatorNames.Run);
            artFacings = unit.Art.Facings;
            body.Show(controller);
            PlayState(UnitAnimState.Idle);
        }

        private IUnitArtBody SelectBody(RuntimeAnimatorController controller, GameObject rig)
        {
            if (frameBody == null && artRenderer != null && artAnimator != null) frameBody = new FrameArtBody(artRenderer, artAnimator);
            IUnitArtBody selected = null;
            if (controller != null && frameBody != null) selected = rig != null ? PartsBodyOf(rig) : frameBody;
            if (selected != frameBody) frameBody?.Hide();
            foreach (var parts in partsBodies.Values)
                if (parts != selected) parts.Hide();
            return selected;
        }

        private PartsArtBody PartsBodyOf(GameObject rig)
        {
            if (partsBodies.TryGetValue(rig, out var parts)) return parts;
            var instance = Instantiate(rig, artRenderer.transform, false);
            instance.name = rig.name;
            // 전투 카메라는 전투 레이어만 그린다 - 프리팹 레이어(Default) 그대로면 파츠가 보이지 않는다.
            var layer = artRenderer.gameObject.layer;
            foreach (var node in instance.GetComponentsInChildren<Transform>(true)) node.gameObject.layer = layer;
            parts = new PartsArtBody(instance);
            partsBodies[rig] = parts;
            return parts;
        }

        // 페이드 중 씬이 내려가면 풀 반환(Unbind)을 거치지 않는다 - 합친 그림 텍스처·메시를 여기서 놓는다.
        private void OnDestroy()
        {
            foreach (var parts in partsBodies.Values) parts.Dispose();
        }

        private void TickAnimation() => TickAnimation(Time.deltaTime);

        // 방향은 공격 중에도 누적만 해 두고(공격 중엔 이동이 멈춰 거의 쌓이지 않는다) 그림은 공격이 끝날 때 반영한다(설계 127 - 공격 도중 뒤집지 않음).
        private void TickAnimation(float deltaTime)
        {
            var changed = false;
            var position = DrawnPosition;
            if (movement.Update(position, deltaTime)) changed |= animState.SetMoving(movement.IsMoving);
            changed |= animState.Tick(deltaTime);
            var turned = facing.Move(position.x - lastFacingPosition.x);
            lastFacingPosition = position;
            if (changed) PlayState(animState.Current);
            else if (turned && animState.Current != UnitAnimState.Attack) ApplyTurn(animState.Current);
        }

        // 피해는 타격 프레임 시점(OnAttacked)에 따로 온다 - 여기서는 그림만 재생한다. 공격 클립이 없는 세트·그림 없는 유닛은 무시.
        // 방향은 공격 시작 때 한 번 정하고 그 공격이 끝날 때까지 유지한다(설계 127 §3) - 재생 중 대상이 넘어가도 그림이 뒤집히지 않게.
        private void HandleAttackStarted(IDamageable target)
        {
            if (attackClipSeconds <= 0f) return;
            if (!animState.StartAttack(attackClipSeconds)) return;
            // 대상 없음(시험 가짜 유닛 등)은 오른쪽으로 본다 - 판정 규칙의 x 같음과 같은 쪽.
            LastAttackSide = target != null ? UnitDirectionalClipRule.SideOf(unit.Position, target.Position) : UnitFacingSide.Right;
            // 공격이 끝난 뒤 대기도 대상 쪽을 본다(설계 129 §3 대기 방향).
            facing.Face(LastAttackSide);
            var (clip, flip) = Choose(UnitAnimState.Attack, LastAttackSide);
            LastAttackFlipped = flip;
            SetArtFlip(flip);
            playingClip = clip;
            body.Play(UnitAnimatorNames.HashOf(UnitAnimState.Attack, clip), 0f);
        }

        // 공격 중 도주로 예비 동작이 취소되면(설계 125 §5.2) 공격 그림을 끊고 이동/대기 그림으로 바꾼다.
        private void HandleAttackCanceled()
        {
            if (usesArt && animState.CancelAttack()) PlayState(animState.Current);
        }

        // 대기·이동 재생 - 같은 상태여도 처음부터(이동↔대기 전환 때 동작 시작 포즈부터, 설계 123 §5.4와 같은 규칙). 방향은 바라보는 방향으로 고른다(설계 129 §5.3).
        // 공격은 대상 방향이 필요해 HandleAttackStarted가 직접 재생한다.
        private void PlayState(UnitAnimState state)
        {
            state = UnitMovementClipRule.Resolve(state, hasWalkClip, hasRunClip);
            var (clip, flip) = Choose(state, facing.Side);
            SetArtFlip(flip);
            playingClip = clip;
            body.Play(UnitAnimatorNames.HashOf(state, clip), 0f);
        }

        // 걷는 중 방향만 바뀌었을 때 - 처음부터 다시 재생하면 걸음 박자가 끊긴다. 같은 칸이면 반전만, 다른 칸이면 지금 진행 위치에서 이어 재생.
        private void ApplyTurn(UnitAnimState state)
        {
            state = UnitMovementClipRule.Resolve(state, hasWalkClip, hasRunClip);
            var (clip, flip) = Choose(state, facing.Side);
            SetArtFlip(flip);
            if (clip == playingClip) return;
            var normalizedTime = body.NormalizedTime % 1f;
            playingClip = clip;
            body.Play(UnitAnimatorNames.HashOf(state, clip), normalizedTime);
        }

        private (UnitDirectionalClip clip, bool flip) Choose(UnitAnimState state, UnitFacingSide side) =>
            UnitDirectionalClipRule.Choose(side, artFacings.For(state), hasLeftClip[(int)state], hasRightClip[(int)state]);

        private void SetArtFlip(bool flip) => body?.SetFlip(flip);

        // 사망·도주 이탈·반환 때 현재 프레임에서 멈춘다(설계 124 - 사망은 현재 프레임 정지). Update가 IsAlive로 멈춰도 Animator는
        // 따로 돌아가므로 속도를 0으로 둔다 - 안 그러면 사망 틴트·페이드 중에 대기 동작이 계속 움직인다.
        private void FreezeArt() => body?.Freeze();

        private void SetFlash(float amount) => body?.SetFlash(amount);

        // 그늘은 단계로 끊겨 있어 경계를 넘을 때만 파츠에 값을 넣는다. 그림 없는 유닛(대체 도형)은 그늘을 받지 않는다.
        private void UpdateShade()
        {
            if (groundShade == null || !usesArt) return;
            var shade = groundShade.ShadeAt(new Vector2(transform.position.x, transform.position.y - footOffset));
            if (shade != appliedShade) SetShade(shade);
        }

        private void SetShade(float amount)
        {
            appliedShade = amount;
            body?.SetShade(amount);
        }

        // 지금 본체 색 - 그림이 있으면 몸체(파츠면 모든 파츠), 없으면 루트 도형.
        private Color BodyColor
        {
            get => usesArt ? body.Color : bodyRenderer.color;
            set
            {
                if (usesArt) body.Color = value;
                else bodyRenderer.color = value;
                footShadow.SetBodyAlpha(value.a);
            }
        }

        /// <summary>화면에 그려진 발 위치. 쓰러졌거나 전장을 떠난 유닛은 false.</summary>
        public bool TryGetFoot(out Vector2 foot)
        {
            foot = new Vector2(transform.position.x, transform.position.y - footOffset);
            return unit != null && unit.IsAlive;
        }

        private void UpdateSortingOrder()
        {
            var position = transform.position;
            var (order, z) = BattleSortingOrder.At(position.y - footOffset, sortsByDepth);
            if (position.z != z) transform.position = new Vector3(position.x, position.y, z);
            if (order == sortingOrder) return;
            sortingOrder = order;
            if (usesArt) body.SetSortingOrder(order);
            else bodyRenderer.sortingOrder = order;
            footShadow.SetBodyOrder(order, sortsByDepth);
        }

        // z는 앞뒤 순서라 그대로 둔다(UpdateSortingOrder).
        private void MoveTo(Vector2 position) => transform.position = new Vector3(position.x, position.y, transform.position.z);

        internal static Vector3 ToWorld(Vector2 position) => new(position.x, position.y, 0f);

        // 피격마다 게이지도 갱신한다 - 마지막 일격은 HP 차감 뒤 사망해 Update가 더는 돌지 않으므로, 여기서 0을 반영해야 빈 게이지로 사라진다.
        private void HandleDamaged(float amount)
        {
            gaugeView?.Tick();
            StartCoroutine(FlashWhite());
        }

        // 근거리만 찌르기 - 원거리의 화살은 투사체 시스템 이벤트로 BattleViewPresenter가 그린다(설계 128 §5.5).
        // 판별은 거리 대신 유닛의 원거리 여부(ProjectileTuning) - 근거리가 우연히 먼 대상을 쳐도 화살처럼 보이지 않게.
        private void HandleAttacked(IDamageable target)
        {
            if (unit.IsRanged) return;
            RequestAttackEffect();
            StartCoroutine(Lunge((target.Position - unit.Position).normalized));
        }

        // 궤적은 그림 노드 자리에 고정한다 - 찌르기 전에 읽어 찌르기 이동에 끌려가지 않게. 그림이 없는 유닛(도형)·힌트 없음(프레임 방식)은 띄우지 않는다.
        private void RequestAttackEffect()
        {
            if (!usesArt || unit.Art.AttackEffect == null || OnAttackEffectRequested == null) return;
            var node = artRenderer.transform;
            OnAttackEffectRequested(new AttackEffectRequest(unit.Art.AttackEffect, node.position, Mathf.Abs(node.lossyScale.x), LastAttackFlipped));
        }

        // 사망 처리 시점(HP 0 도달) 자체는 BattleCharacterUnit.TakeDamage에서 이 이벤트보다 먼저
        // 동기적으로 끝나 있다 - 여기서는 그 결과에 반응하는 순수 연출만 한다. 즉시 진영 색을 사망
        // 색으로 덮고 1.1배로 키운 뒤(§11), 페이드아웃하며 제거해 도주(HandleFled)와 구분한다.
        private void HandleDied()
        {
            FreezeArt();
            SetFlash(0f);
            BodyColor = DeathTintColor;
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
                MoveTo(Vector3.Lerp(origin, peak, t / half));
                yield return null;
            }
            t = 0f;
            while (t < half)
            {
                t += Time.deltaTime;
                MoveTo(Vector3.Lerp(peak, origin, t / half));
                yield return null;
            }
        }


        private void Finish()
        {
            if (onFinished != null) onFinished(this);
            else Destroy(gameObject);
        }

        private IEnumerator FadeOutAndDestroy()
        {
            var elapsed = 0f;
            var startColor = BodyColor;
            while (elapsed < FadeOutSeconds)
            {
                elapsed += Time.deltaTime;
                var alpha = Mathf.Lerp(startColor.a, 0f, elapsed / FadeOutSeconds);
                BodyColor = new Color(startColor.r, startColor.g, startColor.b, alpha);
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
            var startColor = BodyColor;
            while (elapsed < FadeOutSeconds)
            {
                elapsed += Time.deltaTime;
                transform.position += (Vector3)(velocity * Time.deltaTime);
                UpdateSortingOrder();
                var alpha = Mathf.Lerp(startColor.a, 0f, elapsed / FadeOutSeconds);
                BodyColor = new Color(startColor.r, startColor.g, startColor.b, alpha);
                gaugeView?.SetAlpha(alpha);
                yield return null;
            }
            Finish();
        }
    }
}
