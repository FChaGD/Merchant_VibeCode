using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    public interface IBattleCombatant : IDamageable
    {
        bool IsAlly { get; }
        // 직전 틱이 시작될 때의 위치 - 화면이 틱 사이를 보간할 때만 쓴다(설계 162). 전투 계산은 읽지 않는다.
        Vector2 PreviousPosition { get; }
        // 루프가 매 틱 맨 앞에서 부른다 - 직전 위치를 현재 위치로 맞춘다.
        void CapturePreviousPosition();
        bool IsFleeing { get; }
        // 도주 방향×이동속도 - OnFled 이후 뷰가 시뮬레이션 Tick 없이도 같은 방향으로 계속 이동하는
        // 페이드아웃 연출을 만들 수 있도록 하는 뷰 전용 힌트(Icon/MaxHp와 같은 성격). 도주 시작 전에는
        // 의미 없는 값(0벡터)이다.
        Vector2 FleeVelocity { get; }
        // 그림 힌트 묶음 - Icon과 같은 뷰 전용 힌트라 시뮬레이션은 쓰지 않는다. 그림이 없는 유닛은 전부 비어 있고 뷰가 기존 도형 표시를 쓴다.
        // 판정 타이밍은 이 묶음이 아니라 UnitAttackTiming 값으로 따로 받는다.
        UnitCombatArt Art { get; }
        // 원거리 유닛인지(사거리 > ProjectileTuning 기준, 설계 128 §5.1) - 화면이 근접 찌르기 대상을 고를 때 쓴다.
        bool IsRanged { get; }
        // 방진 형성 로직(Docs/기획/시스템/12번 §3.2)이 "이 적이 지금 보호대상을 타겟팅 중인지" 판정해야 해서
        // 추가 - IsFleeing과 같은 성격의 전투 행동 상태 노출(IDamageable이 아니라 여기 두는 이유: 오직
        // Tick/공격 능력이 있는 대상만 타겟 개념이 있다). 타겟이 없으면 null.
        IDamageable CurrentTarget { get; }
        // 방진 형성 로직(Docs/설계/12번 §12.3)이 "이 아군이 보호대상 후보군(RangedDealer/Supporter)에
        // 속하는지" 판정해야 해서 추가 - 방향성 지시 미적용 유닛(적, 또는 아군이라도 tacticsBehaviors
        // 없음)은 역할군 개념이 없어 null(N/A)을 반환한다.
        string RoleGroup { get; }
        // 방진 형성 로직(Docs/설계/12번 §12.4)이 "LocalPositioning.Blocking을 고른 전열 유닛"을
        // 식별해야 해서 추가 - RoleGroup과 같은 이유로 null 가능(적, 또는 방향성 지시 미적용 유닛).
        string Positioning { get; }
        // 방진 형성 로직(Docs/설계/12번 §12.4)이 각 유닛 Tick 이전(코디네이터 Update 시점)에 이미
        // 인식된 적 목록을 읽어야 해서 추가 - IEnemyRecognitionTracker.RecognizedSnapshot을 그대로
        // 전달한다. 방향성 지시 미적용 유닛(적)은 빈 컬렉션(N/A) - Attack/Range와 같은 패턴.
        IReadOnlyCollection<IDamageable> RecognizedEnemies { get; }
        // 아군을 회복하는 유닛인지(기획 156) - 치유사만 남으면 도주하는 판정이 "싸울 수 있는 아군"을 셀 때 쓴다.
        bool IsHealer { get; }
        // 디버깅 전용(Assets/Scripts/Core/Debug/Battle/BattleMoveTargetGizmoView가 캐릭터→목적지
        // 선을 그리는 용도) - 이번 틱 실제로 이동을 시도한 목적지(자기보호/전장 경계 clamp까지
        // 반영된 최종값). 이동 의도가 없으면(공격 중, 도주/복귀 등 이 값을 안 채우는 상태) null.
        // BattleMoveTargetGizmoView를 삭제할 때 이 프로퍼티와 대입부(BattleCharacterUnit)도 함께
        // 제거해도 안전하다 - 다른 로직은 이 값을 읽지 않는다.
        Vector2? DebugMoveTarget { get; }
        event Action OnFled;
        event Action<IDamageable> OnAttacked;
        // 공격 동작 시작(설계 124 §5.1) - 화면의 공격 클립 재생 신호. 피해·OnAttacked는 공격 클립의 타격 프레임 시점에 따로 온다.
        event Action<IDamageable> OnAttackStarted;
        // 공격 중 도주로 예비 동작이 취소됨(설계 125 §5.1) - 화면이 공격 그림을 끊는 신호.
        event Action OnAttackCanceled;
        // 사기 파동(기획 08번 §7.3, 설계 14번)이 자신에게 닿았을 때 MoraleWaveCoordinator가 호출 -
        // 델타를 개인 목표치에 반영하고, 델타가 음수면 §7.6 확률적 붕괴 체크를 1회 굴린다.
        void ReceiveMoraleWave(float delta);
        // 이 유닛이 상대를 처치했을 때(피해자의 TakeDamage 내부에서 공격자 쪽을 향해 호출) - 자기
        // 진영 PartyMorale에 +4를 반영하고 자기 위치를 중심으로 파동을 생성한다(기획 §7.1/§7.3).
        void NotifyKilledEnemy();
        // 아군 치유사의 회복(기획 156). 방어력과 무관하게 그대로 더하고 최대 HP에서 멈춘다. 도주 중에는 받지 않는다 - 전장을 떠나는 유닛이고,
        // 사망 불가 캐릭터는 이탈할 때까지 HP 1을 유지해야 한다. 보호 대상(마차·시설)은 회복 대상이 아니라 IDamageable이 아닌 여기 둔다.
        void ReceiveHeal(float amount);
        void Tick(float deltaTime, IReadOnlyList<IDamageable> targets, IReadOnlyList<IBattleCombatant> sameSideUnits);
    }
}
