// 정점 색상(Vertex Color)을 그대로 화면에 출력하는 최소 unlit 셰이더.
// 조명 계산이 없으므로 점군의 편차 색상이 조명/노멀에 영향받지 않는다.
// Points 토폴로지와 Quad 대안 모두 이 셰이더 하나를 공유한다.
//
// _PointSize 는 MeshTopology.Points 로 그릴 때만 의미가 있다.
// 이 값을 출력하지 않으면 Metal 에서 점 크기가 정의되지 않은 값이 되어
// 점이 제각각 거대한 사각형으로 그려진다(2026-12-04 실측).
// Quad 모드에서는 사각형 크기로 제어하므로 이 값이 무시된다.
Shader "ScanInspect3D/VertexColorUnlit"
{
    Properties
    {
        _PointSize ("Point Size (Points topology only)", Range(1, 64)) = 6
    }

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

            float _PointSize;

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color  : COLOR;   // Mesh.colors32 가 여기로 들어온다
            };

            struct v2f
            {
                float4 pos   : SV_POSITION;
                fixed4 color : COLOR;
                // 점 하나가 차지할 화면 픽셀 크기. Metal 의 [[point_size]] 로 변환된다.
                // 삼각형으로 그릴 때는 래스터라이저가 무시한다.
                float  size  : PSIZE;
            };

            v2f vert(appdata v)
            {
                v2f o;
                // Local(Object) -> World -> View -> Clip 변환을 한 번에 수행
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.size = _PointSize;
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
