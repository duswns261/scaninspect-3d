// 기준 좌표계(데이텀) 전용 unlit 셰이더. 정점 색상을 그대로 쓰되
// 깊이 테스트를 하지 않아 다른 형상에 가려지지 않는다.
//
// 왜 필요한가: 중심축은 배관 내부에 있고 기준 링은 설계면 위에 정확히 놓인다.
// 일반 깊이 테스트로 그리면 중심축은 완전히 가려지고 링은 z-fighting 으로 깜빡인다
// (2026-12-06 실측 — 설계 모드 스크린샷에서 기준선이 테두리 몇 픽셀만 보였다).
// 측정 소프트웨어가 데이텀을 "항상 위" 로 그리는 것과 같은 처리다.
//
// 대가: 깊이 정보가 사라져 기준선이 앞뒤 어디에 있는지 눈으로 구분할 수 없다.
// 기준선은 위치를 읽기 위한 것이지 형상이 아니므로 이 교환을 택했다.
Shader "ScanInspect3D/VertexColorOverlay"
{
    SubShader
    {
        Tags { "RenderType" = "Overlay" "Queue" = "Overlay" }

        Pass
        {
            Cull Off
            ZWrite Off
            ZTest Always

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color  : COLOR;
            };

            struct v2f
            {
                float4 pos   : SV_POSITION;
                fixed4 color : COLOR;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                return i.color;
            }
            ENDCG
        }
    }
    Fallback Off
}
