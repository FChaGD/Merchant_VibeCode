using System;
using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>효과 명령 인자 종류(설계 89 §5.6). 품목·캐릭터 존재는 검증기가 테이블 조회 함수로 확인한다.</summary>
    public enum EventArgKind { Int, PositiveInt, Seconds, ItemId, ItemIdOrRandom, CharacterId, DifficultyMode, WagonKindId, Quiet, Bool, Text }

    /// <summary>명령을 쓸 수 있는 이벤트 장소(설계 109 §3.4) - 상행 시계·도로·전투가 없는 휴식에서 상행 명령을 막는다.</summary>
    public enum EventCommandPlaces { Trip, Rest, Both }

    public sealed class EventCommandSpec
    {
        public string Name { get; }
        /// <summary>검증 오류에 보여 줄 작성 형식.</summary>
        public string Usage { get; }
        public int MinArgs { get; }
        public IReadOnlyList<EventArgKind> Args { get; }
        public EventCommandPlaces Places { get; }

        public EventCommandSpec(string name, string usage, int minArgs, params EventArgKind[] args) : this(name, usage, EventCommandPlaces.Both, minArgs, args) { }

        public EventCommandSpec(string name, string usage, EventCommandPlaces places, int minArgs, params EventArgKind[] args)
        {
            Places = places;
            Name = name;
            Usage = usage;
            MinArgs = minArgs;
            Args = args;
        }
    }

    public sealed class EventFunctionSpec
    {
        public string Name { get; }
        public Type Returns { get; }
        public IReadOnlyList<Type> Parameters { get; }

        public EventFunctionSpec(string name, Type returns, params Type[] parameters)
        {
            Name = name;
            Returns = returns;
            Parameters = parameters;
        }
    }

    /// <summary>
    /// 효과 명령·조건 함수 명세(설계 89 §5.6, 2026-10-16 검진). 효과 등록(EventEffectCommands)·대본 검증(EncounterContentValidator)·Yarn 컴파일 선언
    /// (EventYarnFunctionDeclarations)이 모두 이 표를 읽는다 - 세 곳에 따로 적으면 명령 하나를 더할 때 하나가 빠져 Yarn 컴파일 오류나 검증 오탐이 났다.
    /// 명세는 "무엇을 받는가"만 갖고, 인자 해석·효과 적용은 명령별 메서드가 맡는다. 등록 결과와의 일치는 EditMode 테스트가 확인한다.
    /// </summary>
    public static class EventCommandSpecs
    {
        public const string Battle = "battle";
        public const string Gold = "gold";
        public const string GoodsAdd = "goods_add";
        public const string GoodsRemove = "goods_remove";
        public const string Delay = "delay";
        public const string Difficulty = "difficulty";
        public const string Join = "join";
        public const string Leave = "leave";
        public const string CanDie = "can_die";
        public const string RestEnd = "rest_end";
        public const string RestLog = "rest_log";
        public const string PersonalAdd = "personal_add";
        public const string WagonAdd = "wagon_add";
        public const string Notice = "notice";

        public const string GoldFunction = "gold";
        public const string GoodsFunction = "goods";
        public const string HiredFunction = "hired";

        public static readonly IReadOnlyList<EventCommandSpec> Commands = new[]
        {
            new EventCommandSpec(Battle, "<<battle>>", EventCommandPlaces.Trip, 0),
            new EventCommandSpec(Gold, "<<gold 정수>>", 1, EventArgKind.Int),
            new EventCommandSpec(GoodsAdd, "<<goods_add 품목Id 양수>>", 2, EventArgKind.ItemId, EventArgKind.PositiveInt),
            new EventCommandSpec(GoodsRemove, "<<goods_remove 품목Id|random 양수>>", 2, EventArgKind.ItemIdOrRandom, EventArgKind.PositiveInt),
            new EventCommandSpec(Delay, "<<delay 초>>", EventCommandPlaces.Trip, 1, EventArgKind.Seconds),
            // days 방식만 3번째 인자(일수)를 받는다 - 방식별 개수는 DifficultyArgCount.
            new EventCommandSpec(Difficulty, "<<difficulty 증감 leg|permanent>> 또는 <<difficulty 증감 days 양수>>", EventCommandPlaces.Trip, 2,
                EventArgKind.Int, EventArgKind.DifficultyMode, EventArgKind.PositiveInt),
            // 합류 HP(설계 147 §8) - 생략 시 최대 HP. 빈사 합류 연출용(기획 146 §3.5).
            // quiet = 결과 줄 생략 - 대본이나 다른 명령(companion_join)이 이미 합류를 알리는 자리에서 안내가 겹치지 않게(기획 156).
            new EventCommandSpec(Join, "<<join 캐릭터Id [HP] [quiet]>>", 1, EventArgKind.CharacterId, EventArgKind.PositiveInt, EventArgKind.Quiet),
            new EventCommandSpec(Leave, "<<leave 캐릭터Id>>", 1, EventArgKind.CharacterId),
            // 사망 가능 여부 변경(기획 156 §3.4) - 플레이어에게 알리지 않는다.
            new EventCommandSpec(CanDie, "<<can_die 캐릭터Id true|false>>", 2, EventArgKind.CharacterId, EventArgKind.Bool),
            // 휴식 강제 종료(설계 109 §5.4) - 그날을 미성립으로 끝낸다. 대본은 끝까지 진행한다.
            new EventCommandSpec(RestEnd, "<<rest_end>>", EventCommandPlaces.Rest, 0),
            // 휴식 화면 이벤트 기록에만 남는 결과 문구(설계 109 §5.4) - 효과가 없는 이벤트도 기록에 결과를 보이게. 공백이 있으면 큰따옴표로 묶는다.
            new EventCommandSpec(RestLog, "<<rest_log \"문구\">>", EventCommandPlaces.Rest, 1, EventArgKind.Text),
            // 개인 물품 지급(설계 140 §4) - 개수 생략 시 1.
            new EventCommandSpec(PersonalAdd, "<<personal_add 아이템Id [양수]>>", 1, EventArgKind.ItemId, EventArgKind.PositiveInt),
            // 마차 지급(설계 141 §6) - 마차 로스터에 1대.
            new EventCommandSpec(WagonAdd, "<<wagon_add 마차종류Id>>", 1, EventArgKind.WagonKindId),
            // 알림만 띄운다(설계 178 §4) - 키워드·지역 정보·합류처럼 효과 결과 줄이 없는 획득용. 상태는 바꾸지 않는다.
            new EventCommandSpec(Notice, "<<notice \"문구\">>", 1, EventArgKind.Text),
        };

        public static readonly IReadOnlyList<EventFunctionSpec> Functions = new[]
        {
            new EventFunctionSpec(GoldFunction, typeof(int)),
            new EventFunctionSpec(GoodsFunction, typeof(int), typeof(string)),
            new EventFunctionSpec(HiredFunction, typeof(bool), typeof(string)),
        };

        public static bool TryGetCommand(string name, out EventCommandSpec spec)
        {
            foreach (var candidate in Commands)
            {
                if (candidate.Name != name) continue;
                spec = candidate;
                return true;
            }
            spec = null;
            return false;
        }

        public static bool IsAllowedAt(EventCommandSpec spec, EventPlace place)
            => spec.Places == EventCommandPlaces.Both
               || (place is not (EventPlace.Opening or EventPlace.Town) && (spec.Places == EventCommandPlaces.Rest) == (place == EventPlace.Rest)); // 도착은 상행과 같게(설계 139 §3.1), 오프닝·마을은 공용 명령만(설계 141·149)

        /// <summary>인자 종류가 Yarn 명령 처리기에서 받는 형식.</summary>
        public static Type ClrTypeOf(EventArgKind kind) => kind switch
        {
            EventArgKind.Int or EventArgKind.PositiveInt => typeof(int),
            EventArgKind.Seconds => typeof(float),
            _ => typeof(string),
        };

        /// <summary>difficulty 방식별 인자 개수 - leg·permanent 2개, days 3개.</summary>
        public static int DifficultyArgCount(string mode) => mode == EventRoadDifficultyEffects.DaysMode ? 3 : 2;
    }
}
