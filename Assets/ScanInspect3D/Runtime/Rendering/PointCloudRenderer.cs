using UnityEngine;
using UnityEngine.Rendering;

namespace ScanInspect3D.Runtime.Rendering
{
    /// <summary>
    /// 점군을 <b>Mesh 하나</b>로 그린다. 점 하나당 GameObject 를 만들지 않는다.
    ///
    /// STEP 01 스모크 테스트에서 검증한 방식을 그대로 쓴다:
    /// <c>MeshTopology.Points</c> + 정점 색상 + 셰이더의 <c>PSIZE</c> 출력.
    /// (Metal 은 점 크기를 명시하지 않으면 undefined 이므로 셰이더가 반드시 PSIZE 를 써야 한다.)
    ///
    /// 이 클래스는 좌표와 색 배열을 받아 그리기만 한다.
    /// 점을 어떻게 만들고 무슨 색을 줄지는 호출하는 쪽의 책임이다.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class PointCloudRenderer : MonoBehaviour
    {
        private Mesh _mesh;
        private MeshFilter _filter;

        /// <summary>현재 그려지고 있는 점 개수.</summary>
        public int PointCount { get; private set; }

        private void Awake()
        {
            _filter = GetComponent<MeshFilter>();
            EnsureMesh();
        }

        private void OnDestroy()
        {
            // new Mesh() 로 만든 객체는 네이티브 메모리를 쥐고 있어 GC 대상이 아니다.
            // 직접 해제하지 않으면 Play 를 반복할 때마다 누수된다.
            if (_mesh != null)
            {
                Destroy(_mesh);
                _mesh = null;
            }
        }

        private void EnsureMesh()
        {
            if (_mesh != null) return;

            _mesh = new Mesh { name = "ScanPointCloud" };

            // 16bit 인덱스는 65,535 가 한계다. 10만 점 목표이므로 처음부터 32bit 로 둔다.
            // 비용은 인덱스당 2바이트 추가뿐이다.
            _mesh.indexFormat = IndexFormat.UInt32;

            if (_filter == null) _filter = GetComponent<MeshFilter>();
            _filter.sharedMesh = _mesh;
        }

        /// <summary>
        /// 점군 전체를 교체한다. 좌표는 <b>Unity 단위(m)</b>로 이미 변환된 값이어야 한다.
        /// </summary>
        public void SetPoints(Vector3[] positions, Color32[] colors)
        {
            if (positions == null) throw new System.ArgumentNullException(nameof(positions));
            if (colors == null) throw new System.ArgumentNullException(nameof(colors));
            if (positions.Length != colors.Length)
                throw new System.ArgumentException(
                    $"좌표 {positions.Length}개와 색상 {colors.Length}개의 길이가 다릅니다.");

            EnsureMesh();
            _mesh.Clear();

            var indices = new int[positions.Length];
            for (int i = 0; i < indices.Length; i++) indices[i] = i;

            _mesh.SetVertices(positions);
            _mesh.SetColors(colors);
            _mesh.SetIndices(indices, MeshTopology.Points, 0);

            // bounds 가 비어 있으면 화면 안에 있어도 frustum culling 으로 그려지지 않는다.
            _mesh.RecalculateBounds();

            PointCount = positions.Length;
        }

        /// <summary>
        /// 색상만 교체한다. 좌표와 인덱스는 건드리지 않는다.
        ///
        /// STEP 03 에서 공차를 바꾸거나 분석을 다시 돌릴 때 이 경로를 쓴다.
        /// 점 10만 개의 위치를 다시 만들 필요가 없다 — Vertex Color 를 쓰는 이유다.
        /// </summary>
        public void UpdateColors(Color32[] colors)
        {
            if (colors == null) throw new System.ArgumentNullException(nameof(colors));
            if (_mesh == null || PointCount == 0) return;
            if (colors.Length != PointCount)
                throw new System.ArgumentException(
                    $"색상 {colors.Length}개가 현재 점 개수 {PointCount}개와 다릅니다.");

            _mesh.SetColors(colors);
        }

        /// <summary>
        /// 점군 표시를 켜고 끈다. 메시는 그대로 두고 Renderer 만 끈다 —
        /// 표시 모드를 왕복할 때 100만 점을 다시 올리지 않기 위해서다.
        /// </summary>
        public void SetVisible(bool value)
        {
            var r = GetComponent<MeshRenderer>();
            if (r != null) r.enabled = value;
        }

        /// <summary>점군이 화면에 그려지는 상태인가.</summary>
        public bool IsVisible
        {
            get
            {
                var r = GetComponent<MeshRenderer>();
                return r != null && r.enabled;
            }
        }

        /// <summary>점군을 비운다.</summary>
        public void Clear()
        {
            if (_mesh == null) return;
            _mesh.Clear();
            PointCount = 0;
        }
    }
}
