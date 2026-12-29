using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Core
{
    /// <summary>
    /// 순수 C# 협력 객체. FieldUIController가 최초 1회 생성해 유지하고, IBattleSimulationEvents를
    /// 구독해 매 전투 시작마다 View를 새로 스폰한다(FieldEncounterFlowCoordinator와 같은
    /// Bind/RebindViews 2단 구조 - 이벤트 구독은 최초 1회, 씬 참조 교체는 Field 씬 로드마다).
    /// 시뮬레이션(LiveBattleSimulationRule)은 이 클래스를 전혀 모른다 - 렌더링과 로직을 분리한다.
    /// 유닛 뷰는 풀로 재사용한다(Docs/Refactor/2026-10-26_씬전용.md A-1·A-3) - 배틀 테스트 컨트롤러도 미리보기 뷰를 이 클래스를 통해서만
    /// 만들고 지워, 같은 컨테이너에 생성 경로가 둘이던 것(SS-8)을 하나로 합쳤다. 풀은 이번 씬의 컨테이너에 속하므로 RebindViews마다 새로 만든다.
    /// </summary>
    internal class BattleViewPresenter : IGrassPusherSource
    {
        private bool eventsBound;

        // 월드 오브젝트 전환(Docs/설계/13번) - Canvas 하위 RectTransform이 아니라 BattleWorldRoot
        // 산하 일반 Transform이다(UI 좌표계와 섞이지 않도록).
        private Transform allyContainer;
        private Transform enemyContainer;
        private BattleCharacterUnitView characterViewPrefab;
        private BattleProtectedUnitView protectedViewPrefab;
        private BattlePendingReinforcementView pendingReinforcementViewPrefab;
        private BattleFieldWorldCameraView cameraView;
        private BattleBackgroundGridView backgroundView;

        private ComponentPool<BattleCharacterUnitView> characterPool = new();
        private ComponentPool<BattleProtectedUnitView> protectedPool = new();
        // Field 배치 시간(설계 25번 §6.3) 전투 중 신규 소환 유령 - get-or-create 재사용(매 프레임 갱신되므로
        // 파괴 후 재생성하면 낭비가 크다).
        private readonly List<BattlePendingReinforcementView> activeReinforcementViews = new();

        // 투사체 표시(설계 128 §5.5) - 시뮬레이션 투사체의 발사·소멸 이벤트로 화살 뷰를 풀에서 꺼내고 돌려놓는다.
        // 프리팹 없이 이번 씬 컨테이너에 비활성 원본을 하나 만들어 복제한다(인스톨러·씬 편집 불필요).
        private BattleProjectileSystem projectiles;
        // 이번 전투의 틱 진행 - 유닛·투사체 뷰가 틱 사이를 보간한다(설계 162).
        private IBattleTickReader clock;
        private BattleProjectileView projectileTemplate;
        private ComponentPool<BattleProjectileView> projectilePool = new();
        private readonly Dictionary<BattleProjectile, BattleProjectileView> projectileViews = new();
        // 근접 공격 궤적(설계 155 §5.4) - 화살과 같이 코드 템플릿 하나를 풀로 재사용한다.
        private BattleAttackEffectView attackEffectTemplate;
        private ComponentPool<BattleAttackEffectView> attackEffectPool = new();
        private Transform attackLayer;
        // 발사자 뷰 - 이번 공격 그림이 반전됐는지(설계 127)를 읽어 화살이 반대쪽 활에서 나가게 한다.
        private readonly Dictionary<IBattleCombatant, BattleCharacterUnitView> characterViews = new();

        public void Bind(IBattleSimulationEvents simulationEvents)
        {
            if (eventsBound) return;

            simulationEvents.OnSimulationBuilt += Present;
            // Field 배치 시간(Docs/설계/25번 §6.2) 타이머가 전투 도중 완료돼 아군이 늦게 합류할 때 -
            // OnSimulationBuilt(전투 시작 1회)에는 반영되지 않는 유닛이라 뷰를 별도로 스폰해야 한다.
            simulationEvents.OnAllySpawnedMidBattle += unit => SpawnCharacter(unit, isAlly: true);
            simulationEvents.OnPendingReinforcementsChanged += HandlePendingReinforcementsChanged;
            eventsBound = true;
        }

        public void RebindViews(
            Transform allyContainer, Transform enemyContainer,
            BattleCharacterUnitView characterViewPrefab, BattleProtectedUnitView protectedViewPrefab,
            BattlePendingReinforcementView pendingReinforcementViewPrefab,
            BattleFieldWorldCameraView cameraView, BattleBackgroundGridView backgroundView)
        {
            this.allyContainer = allyContainer;
            this.enemyContainer = enemyContainer;
            this.characterViewPrefab = characterViewPrefab;
            this.protectedViewPrefab = protectedViewPrefab;
            this.pendingReinforcementViewPrefab = pendingReinforcementViewPrefab;
            this.cameraView = cameraView;
            this.backgroundView = backgroundView;
            if (backgroundView != null) backgroundView.SetGrassPusherSource(this);
            // 이전 씬 컨테이너의 인스턴스는 씬과 함께 파괴됐다 - 참조만 버린다.
            characterPool = new ComponentPool<BattleCharacterUnitView>();
            protectedPool = new ComponentPool<BattleProtectedUnitView>();
            activeReinforcementViews.Clear();
            projectilePool = new ComponentPool<BattleProjectileView>();
            projectileTemplate = null;
            projectileViews.Clear();
            attackEffectPool = new ComponentPool<BattleAttackEffectView>();
            attackEffectTemplate = null;
            attackLayer = null;
            characterViews.Clear();
        }

        private void Present(BattleSimulationLoop simulation)
        {
            ClearAll();
            clock = simulation.Clock;
            BindProjectiles(simulation.Projectiles);
            // 유닛을 스폰하기 전에 이번 전투의 전장 크기로 카메라/배경을 먼저 리셋한다(기획 §5) -
            // 리셋 시점을 스폰 직전으로 맞춰야 이전 전투의 확대 상태/타일 배치가 새 유닛에 잠깐이라도
            // 안 맞게 겹쳐 보이지 않는다.
            cameraView?.ConfigureFieldBounds(simulation.FieldRadius);
            backgroundView?.ConfigureField(simulation.SpawnRadius);
            foreach (var unit in simulation.Allies) SpawnCharacter(unit, isAlly: true);
            foreach (var unit in simulation.Enemies) SpawnCharacter(unit, isAlly: false);
            foreach (var unit in simulation.ProtectedUnits) SpawnProtected(unit);
        }

        /// <summary>유닛 뷰를 풀에서 꺼내 바인딩한다. 사망·도주 페이드가 끝나면 스스로 반환된다. 프리팹·컨테이너가 없으면 null.</summary>
        public BattleCharacterUnitView SpawnCharacter(IBattleCombatant unit, bool isAlly)
        {
            var parent = isAlly ? allyContainer : enemyContainer;
            if (characterViewPrefab == null || parent == null) return null;
            var rig = unit.Art.Rig;
            var view = characterPool.Rent(characterViewPrefab, parent, rig != null && BattleOptimization.ViewPrewarm ? free => free.HasRig(rig) : null);
            view.Bind(unit, Release, clock, backgroundView);
            // 구독 해제는 뷰의 Unbind가 한다(반환·전체 정리 공통).
            view.OnAttackEffectRequested += HandleAttackEffectRequested;
            characterViews[unit] = view;
            return view;
        }

        /// <summary>예상 유닛의 뷰를 미리 만들어 풀에 넣는 단계들(Docs/설계/172번 §8). 로딩이 한 프레임에 하나씩 실행한다.</summary>
        public IEnumerable<Action> CreatePrewarmSteps(IExpectedBattleUnitReader expectedUnits)
        {
            if (!BattleOptimization.ViewPrewarm || expectedUnits == null || characterViewPrefab == null || allyContainer == null) yield break;
            var expected = new List<IReadOnlyList<UnitCombatArt>>();
            yield return () => expectedUnits.CollectExpectedUnits(expected);

            var prepared = new List<BattleCharacterUnitView>();
            for (var i = 0; i < expected.Count; i++)
            {
                var arts = expected[i];
                yield return () =>
                {
                    var view = characterPool.Rent(characterViewPrefab, allyContainer);
                    prepared.Add(view);
                    // 준비 중인 뷰가 풀 자국이나 화면에 잡히지 않게 끈다. 바로 반환하면 다음 단계가 같은 뷰를 다시 꺼낸다.
                    view.gameObject.SetActive(false);
                    foreach (var art in arts) view.Prewarm(art.Rig);
                };
            }
            yield return () =>
            {
                foreach (var view in prepared) characterPool.Return(view);
            };
        }

        /// <summary>풀을 누르는 것 - 서 있는 유닛과 마차·시설(잔해 포함). 쓰러지거나 도주한 유닛은 빠져 자국이 복원된다(Docs/설계/168번 §5).</summary>
        public void CollectPushers(List<GrassPusher> into)
        {
            // 매 프레임 불린다 - IReadOnlyList를 foreach로 돌면 열거자가 힙에 할당된다.
            for (var i = 0; i < characterPool.Active.Count; i++)
            {
                var view = characterPool.Active[i];
                if (view != null && view.TryGetFoot(out var foot)) into.Add(new GrassPusher(foot, 0f));
            }
            for (var i = 0; i < protectedPool.Active.Count; i++)
            {
                var view = protectedPool.Active[i];
                if (view != null) into.Add(view.GrassPusher);
            }
        }

        private void SpawnProtected(IDamageable unit)
        {
            if (protectedViewPrefab == null || allyContainer == null) return;
            protectedPool.Rent(protectedViewPrefab, allyContainer).Bind(unit, backgroundView);
        }

        /// <summary>뷰 하나를 풀로 돌려보낸다(배틀 테스트 배치 취소 등). 이미 반환된 뷰는 무시한다.</summary>
        public void Release(BattleCharacterUnitView view)
        {
            if (view == null) return;
            RemoveCharacterView(view);
            view.Unbind();
            characterPool.Return(view);
        }

        /// <summary>한쪽 진영 컨테이너의 유닛 뷰만 반환한다(배틀 테스트 적 구성 적용).</summary>
        public void ClearSide(bool isAlly)
        {
            var parent = isAlly ? allyContainer : enemyContainer;
            for (var i = characterPool.Active.Count - 1; i >= 0; i--)
            {
                var view = characterPool.Active[i];
                if (view != null && view.transform.parent == parent) Release(view);
            }
        }

        // Field 배치 시간(설계 25번 §6.3) - 전투 중 매 프레임 전체 목록을 받아
        // get-or-create로 재사용한다. 개수가 줄면 남는 인스턴스는 숨기기만 하고 파괴하지 않는다.
        private void HandlePendingReinforcementsChanged(IReadOnlyList<PendingReinforcementInfo> pending)
        {
            if (pendingReinforcementViewPrefab == null || allyContainer == null) return;

            while (activeReinforcementViews.Count < pending.Count)
            {
                activeReinforcementViews.Add(UnityEngine.Object.Instantiate(pendingReinforcementViewPrefab, allyContainer));
            }

            for (var i = 0; i < activeReinforcementViews.Count; i++)
            {
                if (i < pending.Count)
                {
                    activeReinforcementViews[i].gameObject.SetActive(true);
                    activeReinforcementViews[i].Bind(pending[i].Position, pending[i].RemainingSeconds);
                }
                else
                {
                    activeReinforcementViews[i].gameObject.SetActive(false);
                }
            }
        }

        /// <summary>
        /// 다음 전투 시작 시 이전 전투의 뷰가 남아있지 않도록 전부 반환한다. 개별 뷰는 사망/도주 페이드 뒤 스스로 반환되지만,
        /// 전투가 도중에 끝나거나(살아남은 유닛) 배틀 테스트가 초기화될 때를 위한 것이다. 대기 증원 유령은 숨기기만 한다(재사용).
        /// </summary>
        public void ClearAll()
        {
            characterViews.Clear();
            projectileViews.Clear();
            projectilePool.ReturnAll(view => view.Unbind());
            attackEffectPool.ReturnAll(view => view.Stop());
            characterPool.ReturnAll(view => view.Unbind());
            protectedPool.ReturnAll(view => view.Unbind());
            foreach (var view in activeReinforcementViews) { if (view != null) view.gameObject.SetActive(false); }
        }
    
        // 전투가 바뀌면 이전 전투 투사체 구독을 끊는다 - 루프와 함께 버려진 투사체가 다시 이벤트를 내지 않지만, 참조를 남기지 않기 위함.
        private void BindProjectiles(BattleProjectileSystem next)
        {
            if (projectiles != null)
            {
                projectiles.OnLaunched -= HandleProjectileLaunched;
                projectiles.OnFinished -= HandleProjectileFinished;
            }
            projectiles = next;
            if (projectiles == null) return;
            projectiles.OnLaunched += HandleProjectileLaunched;
            projectiles.OnFinished += HandleProjectileFinished;
        }

        private void HandleProjectileLaunched(BattleProjectile projectile)
        {
            if (allyContainer == null) return;
            if (projectileTemplate == null)
            {
                var templateGo = new GameObject("ProjectileTemplate", typeof(SpriteRenderer), typeof(BattleProjectileView));
                templateGo.layer = allyContainer.gameObject.layer;
                templateGo.transform.SetParent(allyContainer, false);
                templateGo.SetActive(false);
                projectileTemplate = templateGo.GetComponent<BattleProjectileView>();
            }
            var view = projectilePool.Rent(projectileTemplate, allyContainer);
            var flipped = characterViews.TryGetValue(projectile.Shooter, out var shooterView) && shooterView.LastAttackFlipped;
            view.Bind(projectile, projectile.Shooter.Art.Projectile, flipped, projectile.Shooter.IsAlly, clock);
            projectileViews[projectile] = view;
        }

        private void HandleAttackEffectRequested(AttackEffectRequest request)
        {
            if (allyContainer == null) return;
            EnsureAttackLayer();
            if (attackEffectTemplate == null)
            {
                var templateGo = new GameObject("AttackEffectTemplate", typeof(SpriteRenderer), typeof(BattleAttackEffectView));
                templateGo.layer = allyContainer.gameObject.layer;
                templateGo.transform.SetParent(attackLayer, false);
                templateGo.SetActive(false);
                attackEffectTemplate = templateGo.GetComponent<BattleAttackEffectView>();
            }
            attackEffectPool.Rent(attackEffectTemplate, attackLayer).Play(request, attackEffectPool.Return);
        }

        // 공격 표현 층 - 새 공격 표현(궤적·타격·파티클 등)은 반드시 이 아래에 만든다. SortingGroup이 자식 전체를 한 덩어리로 정렬해서, 자식의 종류나
        // 자체 순서 값과 무관하게 항상 풀·유닛보다 앞에 온다(Docs/설계/165번 §5) - 표현마다 순서를 지정하면 새로 만들 때 빠뜨려 풀에 가려진다.
        private void EnsureAttackLayer()
        {
            if (attackLayer != null) return;
            var go = new GameObject("AttackLayer", typeof(SortingGroup)) { layer = allyContainer.gameObject.layer };
            go.transform.SetParent(allyContainer, false);
            go.GetComponent<SortingGroup>().sortingOrder = BattleSortingOrder.WorldOverlay;
            attackLayer = go.transform;
        }

        private void HandleProjectileFinished(BattleProjectile projectile, bool hit)
        {
            if (projectileViews.Remove(projectile, out var view)) view.FinishOnNextTick(ReleaseProjectile);
        }

        private void ReleaseProjectile(BattleProjectileView view)
        {
            view.Unbind();
            projectilePool.Return(view);
        }

        private void RemoveCharacterView(BattleCharacterUnitView view)
        {
            foreach (var pair in characterViews)
            {
                if (pair.Value != view) continue;
                characterViews.Remove(pair.Key);
                return;
            }
        }
    }
}
