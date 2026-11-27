// 유닛 그림 피격 연출용 스프라이트 셰이더(Docs/설계/123번 §5.4). 기존 피격은 렌더러 색에 흰색을 곱했는데, 실제 그림은 흰색을 곱해도
// 원래 색 그대로라 번쩍임이 안 보인다 - _Flash(0~1)만큼 RGB를 흰색으로 보간해 덮는다.
// 정점 색(SpriteRenderer.color) 곱하기는 유지해야 사망 틴트·페이드아웃이 그대로 동작한다. _Flash는 MaterialPropertyBlock으로 유닛마다 넣는다.
Shader "Game/SpriteFlash"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Flash ("Flash Amount", Range(0, 1)) = 0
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
            #include "UnityCG.cginc"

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
            };

            sampler2D _MainTex;
            float _Flash;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                c.rgb = lerp(c.rgb, i.color.rgb, _Flash); // 덮는 색 = 렌더러 색(평소 흰색) - 사망 틴트 중엔 _Flash가 0이라 영향 없음
                c.rgb *= c.a; // 미리 곱한 알파(Blend One OneMinusSrcAlpha)
                return c;
            }
            ENDCG
        }
    }
}
