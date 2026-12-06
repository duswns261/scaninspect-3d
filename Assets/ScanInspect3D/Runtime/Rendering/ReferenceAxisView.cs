using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ScanInspect3D.Runtime.Rendering
{
    /// <summary>
    /// 설계 기준 좌표계를 선으로 그린다. 중심축, 설계 윤곽 링, 방위 스포크, 축방향 눈금.
    ///
    /// <b>왜 필요한가.</b> 점군만 띄우면 보는 사람은 "무엇을 기준으로 벗어났다는 것인지"를
    /// 알 수 없다. 편차는 항상 <i>기준</i>에 대한 값이고, 그 기준이 화면에 없으면
    /// 색칠된 점은 근거 없는 주장이 된다. 이 뷰가 화면에 나온 기준선이다.
    ///
    /// <b>구현 방식.</b> 점군과 같은 전략을 쓴다 — GameObject 를 선마다 만들지 않고
    /// <c>MeshTopology.Lines</c> 메시 하나에 전부 담는다. 셰이더도 점군과 공유한다
    /// (PSIZE 는 선 래스터라이저가 무시하므로 해롭지 않다).
    ///
    /// <b>치수의 출처.</b> 반지름·길이는 <see cref="Build"/> 의 인자로 받는다.
    /// 이 클래스가 스스로 설계값을 들고 있으면 Core 와 어긋날 수 있다.
    ///
    /// ⚠️ 링은 72각형 근사다. 거리 판정의 기준은 여전히 수학적 원통이며
    /// 이 선은 사람이 보기 위한 것이다.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class ReferenceAxisView : MonoBehaviour
    {
        /// <summary>링 하나를 몇 개의 선분으로 근사하는가.</summary>
        public const int RingSegments = 72;

        [Header("표시")]
        [SerializeField] private bool visible = true;

        // 설계 원통은 하늘빛을 받아 연한 청회색으로 렌더된다. 기준선이 그 색과
        // 가까우면 화면에서도 픽셀 검사에서도 구분되지 않는다 — 채도를 높게 잡는다.
        [Header("색상")]
        [SerializeField] private Color32 axisColor = new Color32(0, 245, 255, 255);
        [SerializeField] private Color32 ringColor = new Color32(0, 200, 245, 255);
        [SerializeField] private Color32 spokeColor = new Color32(0, 150, 200, 255);
        [SerializeField] private Color32 tickColor = new Color32(120, 255, 245, 255);

        [Header("눈금 (mm)")]
        [SerializeField, Min(1f)] private float minorTickMm = 250f;
        [SerializeField, Min(1f)] private float majorTickMm = 1000f;

        // 기준선은 깊이 테스트 없이 그린다. 중심축은 배관 내부에 있어 일반 렌더로는
        // 완전히 가려지고, 링은 설계면 위에 정확히 놓여 z-fighting 이 난다.
        // Shader.Find 는 에디터와 Play 모드에서 동작한다. 독립 빌드로 뽑을 일이
        // 생기면 Always Included Shaders 에 넣거나 이 필드를 지정해야 한다.
        public const string OverlayShaderName = "ScanInspect3D/VertexColorOverlay";

        [Header("재질 (비우면 오버레이 셰이더를 찾아 자동 생성)")]
        [SerializeField] private Material lineMaterial;

        private Mesh _mesh;
        private MeshFilter _filter;
        private Material _ownedMaterial;

        /// <summary>현재 메시에 들어 있는 선분 개수.</summary>
        public int SegmentCount { get; private set; }

        public bool IsVisible => visible;

        private void Awake()
        {
            _filter = GetComponent<MeshFilter>();
            EnsureMaterial();
        }

        private void OnDestroy()
        {
            // Mesh/Material 은 네이티브 자원을 쥐고 있어 GC 대상이 아니다.
            if (_mesh != null) { Destroy(_mesh); _mesh = null; }
            if (_ownedMaterial != null) { Destroy(_ownedMaterial); _ownedMaterial = null; }
        }

        private void EnsureMaterial()
        {
            var renderer = GetComponent<MeshRenderer>();
            if (renderer == null) return;

            if (lineMaterial != null)
            {
                renderer.sharedMaterial = lineMaterial;
                return;
            }

            if (renderer.sharedMaterial != null) return;

            Shader shader = Shader.Find(OverlayShaderName);
            if (shader == null)
            {
                Debug.LogWarning($"[ReferenceAxis] 셰이더 {OverlayShaderName} 를 찾지 못했습니다. " +
                                 "기준선이 보이지 않거나 형상에 가려집니다.");
                return;
            }

            _ownedMaterial = new Material(shader) { name = "ReferenceAxisLines" };
            renderer.sharedMaterial = _ownedMaterial;
        }

        /// <summary>기준 좌표계를 설계 치수(mm)로부터 다시 만든다.</summary>
        public void Build(double radiusMm, double lengthMm)
        {
            if (radiusMm <= 0.0 || lengthMm <= 0.0)
                throw new System.ArgumentOutOfRangeException(
                    nameof(radiusMm), $"설계 치수가 유효하지 않습니다: R={radiusMm}, L={lengthMm}");

            if (_filter == null) _filter = GetComponent<MeshFilter>();
            EnsureMaterial();

            float r = (float)(radiusMm / 1000.0);   // mm → m. 점군과 같은 규칙.
            float l = (float)(lengthMm / 1000.0);

            var verts = new List<Vector3>();
            var cols = new List<Color32>();

            void Line(Vector3 a, Vector3 b, Color32 c)
            {
                verts.Add(a); cols.Add(c);
                verts.Add(b); cols.Add(c);
            }

            // ── 중심축 ─────────────────────────────────────────────────────
            // 양 끝으로 반지름의 20% 만큼 넘겨 그려서 축이 원통에서 삐져나오게 한다.
            float overhang = r * 0.2f;
            Line(new Vector3(0f, -overhang, 0f), new Vector3(0f, l + overhang, 0f), axisColor);

            // ── 설계 윤곽 링: 양 끝과 중앙 ────────────────────────────────
            foreach (float y in new[] { 0f, l * 0.5f, l })
            {
                for (int s = 0; s < RingSegments; s++)
                {
                    float a0 = 2f * Mathf.PI * s / RingSegments;
                    float a1 = 2f * Mathf.PI * (s + 1) / RingSegments;
                    Line(new Vector3(Mathf.Cos(a0) * r, y, Mathf.Sin(a0) * r),
                         new Vector3(Mathf.Cos(a1) * r, y, Mathf.Sin(a1) * r),
                         ringColor);
                }
            }

            // ── 방위 스포크: 중앙 단면의 0·90·180·270도 ──────────────────
            // 정합 추정이 내놓는 각도(EstimatedOffsetAngleDegrees)를 화면에서
            // 읽으려면 각도의 0 기준이 보여야 한다. +X 가 0도다.
            for (int q = 0; q < 4; q++)
            {
                float a = 2f * Mathf.PI * q / 4f;
                Line(new Vector3(0f, l * 0.5f, 0f),
                     new Vector3(Mathf.Cos(a) * r, l * 0.5f, Mathf.Sin(a) * r),
                     spokeColor);
            }

            // ── 축방향 눈금: +X 쪽 바깥으로 뻗는 짧은 선 ──────────────────
            // 길이 방향 위치를 눈으로 셀 수 있게 한다. 큰 눈금이 더 길다.
            for (double y = 0.0; y <= lengthMm + 1e-9; y += minorTickMm)
            {
                bool major = System.Math.Abs(y % majorTickMm) < 1e-6
                             || System.Math.Abs(y % majorTickMm - majorTickMm) < 1e-6;
                float len = r * (major ? 0.14f : 0.07f);
                float ym = (float)(y / 1000.0);
                Line(new Vector3(r, ym, 0f), new Vector3(r + len, ym, 0f), tickColor);
            }

            if (_mesh == null)
            {
                _mesh = new Mesh { name = "ReferenceAxis" };
                _mesh.indexFormat = IndexFormat.UInt32;
                _filter.sharedMesh = _mesh;
            }

            _mesh.Clear();

            var indices = new int[verts.Count];
            for (int i = 0; i < indices.Length; i++) indices[i] = i;

            _mesh.SetVertices(verts);
            _mesh.SetColors(cols);
            _mesh.SetIndices(indices, MeshTopology.Lines, 0);
            _mesh.RecalculateBounds();

            SegmentCount = verts.Count / 2;
            SetVisible(visible);
        }

        public void SetVisible(bool value)
        {
            visible = value;
            var renderer = GetComponent<MeshRenderer>();
            if (renderer != null) renderer.enabled = value;
        }
    }
}
