// 정점 색상(Vertex Color)을 그대로 화면에 출력하는 최소 unlit 셰이더.
// 조명 계산이 없으므로 점군의 편차 색상이 조명/노멀에 영향받지 않는다.
// Points 토폴로지와 Quad 대안 모두 이 셰이더 하나를 공유한다.
Shader "ScanInspect3D/VertexColorUnlit"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            // 점/빌보드는 앞뒤 구분이 없으므로 백페이스 컬링을 끈다.
            Cull Off
            ZWrite On
            ZTest LEqual

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color  : COLOR;   // Mesh.colors32 가 여기로 들어온다
            };

            struct v2f
            {
                float4 pos   : SV_POSITION;
                fixed4 color : COLOR;
            };

            v2f vert(appdata v)
            {
                v2f o;
                // Local(Object) -> World -> View -> Clip 변환을 한 번에 수행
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
