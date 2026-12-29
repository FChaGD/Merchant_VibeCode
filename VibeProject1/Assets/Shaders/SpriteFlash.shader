// 유닛 그림 피격 연출용 스프라이트 셰이더(Docs/설계/123번 §5.4). 기존 피격은 렌더러 색에 흰색을 곱했는데, 실제 그림은 흰색을 곱해도
// 원래 색 그대로라 번쩍임이 안 보인다 - _Flash(0~1)만큼 RGB를 흰색으로 보간해 덮는다.
// 정점 색(SpriteRenderer.color) 곱하기는 유지해야 사망 틴트·페이드아웃이 그대로 동작한다. _Flash는 MaterialPropertyBlock으로 유닛마다 넣는다.
// _Composite = 1이면 파츠를 합친 텍스처(PartsComposite)를 그린다 - 이미 알파가 곱해져 있어 투명도(_Alpha·정점 알파)만 전체에 한 번 곱한다. 같은 셰이더에 두는 이유는
// 파츠 프리팹이 참조하는 머티리얼에서 복제해 쓰면 빌드 포함을 따로 챙기지 않아도 되기 때문이다. UI 표시도 같이 쓰므로 RectMask2D 자르기를 지원한다.
Shader "Game/SpriteFlash"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Flash ("Flash Amount", Range(0, 1)) = 0
        _Shade ("Ground Shade (구름 그늘)", Range(0, 1)) = 0
        [HideInInspector] _Composite ("Composite Texture", Float) = 0
        [HideInInspector] _Alpha ("Composite Alpha", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 local : TEXCOORD1; // UI 자르기 판정용 캔버스 좌표
            };

            sampler2D _MainTex;
            float _Flash;
            float _Shade;
            float _Composite;
            float _Alpha;
            float4 _ClipRect;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                o.local = v.vertex.xy;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv);
                if (_Composite > 0.5)
                {
                    tex *= i.color.a * _Alpha;
                    #ifdef UNITY_UI_CLIP_RECT
                    tex *= UnityGet2DClipping(i.local, _ClipRect);
                    #endif
                    return tex;
                }
                fixed4 c = tex * i.color;
                c.rgb *= 1.0 - _Shade; // 깜빡임보다 먼저 - 피격 흰색은 그늘에서도 그대로 보여야 한다
                c.rgb = lerp(c.rgb, i.color.rgb, _Flash); // 덮는 색 = 렌더러 색(평소 흰색) - 사망 틴트 중엔 _Flash가 0이라 영향 없음
                c.rgb *= c.a; // 미리 곱한 알파(Blend One OneMinusSrcAlpha)
                return c;
            }
            ENDCG
        }
    }
}
