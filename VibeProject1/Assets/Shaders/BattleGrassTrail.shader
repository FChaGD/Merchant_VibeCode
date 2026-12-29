// 풀 자국 지도 갱신(Docs/설계/172번 §7). 규칙은 CpuBattleGrassTrailMap과 같다 - 한쪽을 고치면 다른 쪽도 고친다(BattleGrassTrailTests가 두 결과를 비교한다).
// 상태 = (눕는 방향 x 세기, 눌린 세기). 픽셀 번호가 곧 자국 칸 번호다.
Shader "Hidden/Game/BattleGrassTrail"
{
    SubShader
    {
        Cull Off

        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"

        #define MIN_DISTANCE 1e-3
        #define PRESS_SPEED 8.0
        #define TURN_SPEED 9.948377 // 570도/초

        Texture2D<float4> _State;
        float4 _Field; // 한 변(m), 칸 크기(m), 눕는 폭(m), 경과 시간(초)
        float _RecoverSeconds;

        // 텍스처의 첫 행이 전장 아래쪽이 되게 한다 - CPU 방식의 배열 순서와 같아야 셰이더가 두 방식을 똑같이 읽는다.
        float4 ToClip(float2 uv)
        {
            float2 clip = uv * 2.0 - 1.0;
            #if UNITY_UV_STARTS_AT_TOP
            clip.y = -clip.y;
            #endif
            return float4(clip, 0.5, 1.0);
        }
        ENDHLSL

        // 누르는 것마다 사각형 하나 - 칸마다 가장 세게 누르는 것이 남도록 세기를 깊이로 쓴다.
        Pass
        {
            ZTest Less
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            StructuredBuffer<float3> _Pushers; // 전장 왼쪽 아래 기준 위치(m), 몸 반경(m)

            struct v2f
            {
                float4 pos : SV_POSITION;
                nointerpolation float3 pusher : TEXCOORD0;
            };

            v2f vert(uint vertex : SV_VertexID, uint instance : SV_InstanceID)
            {
                static const float2 corners[6] = { float2(-1, -1), float2(-1, 1), float2(1, -1), float2(1, -1), float2(-1, 1), float2(1, 1) };
                v2f o;
                o.pusher = _Pushers[instance];
                o.pos = ToClip((o.pusher.xy + corners[vertex] * (o.pusher.z + _Field.z)) / _Field.x);
                return o;
            }

            float4 frag(v2f i, out float depth : SV_Depth) : SV_Target
            {
                uint2 cell = (uint2)i.pos.xy;
                float2 offset = (cell + 0.5) * _Field.y - i.pusher.xy;
                float dist = length(offset);
                if (dist >= i.pusher.z + _Field.z) discard;
                float outside = max(0.0, dist - i.pusher.z) / _Field.z;
                float strength = 1.0 - outside * outside;

                // 발 정중앙은 바깥이 없다 - 이미 누운 방향을 유지하고, 없으면 화면 앞쪽으로 눕힌다.
                float2 current = _State.Load(int3(cell, 0)).xy;
                float2 direction = dist > MIN_DISTANCE ? offset / dist : any(current != 0.0) ? normalize(current) : float2(0.0, -1.0);
                #if UNITY_REVERSED_Z
                depth = strength;
                #else
                depth = 1.0 - strength;
                #endif
                return float4(direction * strength, strength, 0.0);
            }
            ENDHLSL
        }

        Pass
        {
            ZTest Always
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            Texture2D<float4> _Target;

            float4 vert(uint vertex : SV_VertexID) : SV_POSITION
            {
                return ToClip(float2((vertex << 1) & 2, vertex & 2));
            }

            float MoveTowards(float from, float to, float step)
            {
                return abs(to - from) <= step ? to : from + sign(to - from) * step;
            }

            // 세기와 방향을 따로 바꾼다 - 벡터를 그대로 옮기면 반대 방향으로 바뀔 때 0을 지나 방금 만든 자국이 지워진다.
            float2 PressToward(float2 current, float2 target, float deltaTime)
            {
                float strength = length(target);
                float now = length(current);
                if (now < MIN_DISTANCE) return target * (min(strength, PRESS_SPEED * deltaTime) / strength);
                float from = atan2(current.y, current.x);
                float turn = atan2(target.y, target.x) - from;
                turn -= TWO_PI * floor((turn + PI) / TWO_PI);
                if (turn <= -PI + 1e-5) turn = PI; // 정반대는 CPU 방식(Mathf.DeltaAngle)과 같은 쪽으로 돈다.
                float angle = from + clamp(turn, -TURN_SPEED * deltaTime, TURN_SPEED * deltaTime);
                return float2(cos(angle), sin(angle)) * MoveTowards(now, strength, PRESS_SPEED * deltaTime);
            }

            float4 frag(float4 pos : SV_POSITION) : SV_Target
            {
                int3 cell = int3(pos.xy, 0);
                float2 current = _State.Load(cell).xy;
                float2 target = _Target.Load(cell).xy;
                float now = length(current);
                float faded = now - _Field.w / _RecoverSeconds;
                float2 value = faded > 0.0 ? current * (faded / now) : 0.0;
                if (dot(target, target) > dot(value, value)) value = PressToward(current, target, _Field.w);
                return float4(value, min(1.0, length(value)), 0.0);
            }
            ENDHLSL
        }
    }
}
