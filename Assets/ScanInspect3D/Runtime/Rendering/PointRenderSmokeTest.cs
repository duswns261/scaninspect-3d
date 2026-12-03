using UnityEngine;

namespace ScanInspect3D.Runtime.Rendering
{
    /// <summary>
    /// STEP 01 전용 스모크 테스트.
    /// 목적: "점군을 하나의 Mesh로, 정점 색상으로, macOS Metal 화면에 실제로 그릴 수 있는가"만 확인한다.
    /// 점 하나당 GameObject를 만들지 않고, 정점 배열 하나 + 인덱스 배열 하나로 전체를 그린다.
    ///
    /// STEP 02에서 실제 PointCloudRenderer 로 대체하며, 그때 이 파일은 삭제한다.
    /// 여기서 만드는 좌표는 의미 없는 샘플이며 스캔 데이터 생성 로직이 아니다.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class PointRenderSmokeTest : MonoBehaviour
    {
        public enum RenderMode
        {
            /// <summary>점당 정점 1개 / 인덱스 1개. GPU·드라이버에 따라 1픽셀로만 보일 수 있다.</summary>
            Points = 0,

            /// <summary>점당 정점 4개 / 인덱스 6개(삼각형 2개). 카메라를 향하는 빌보드로 크기를 직접 제어한다.</summary>
            Quad = 1,
        }

        [Header("판정 대상")]
        [SerializeField] private RenderMode mode = RenderMode.Points;
        [SerializeField, Min(1)] private int pointCount = 100;

        [Header("샘플 배치 (의미 없는 테스트용 값)")]
        [Tooltip("카메라 앞 평면에 점을 흩뿌릴 범위(m).")]
        [SerializeField] private Vector2 spread = new Vector2(2f, 1.2f);

        [Tooltip("Quad 모드에서 점 하나의 한 변 길이(m).")]
        [SerializeField, Min(0.0001f)] private float quadSize = 0.03f;

        [Header("세 색상 구분 확인용")]
        [SerializeField] private Color32 colorPass = new Color32(0, 200, 80, 255);     // 녹색
        [SerializeField] private Color32 colorNear = new Color32(255, 150, 0, 255);    // 주황
        [SerializeField] private Color32 colorFail = new Color32(230, 40, 40, 255);    // 빨강

        private Mesh _mesh;

        private void Start()
        {
            LogGraphicsEnvironment();
            Rebuild();
        }

        private void OnDestroy()
        {
            // MonoBehaviour 가 만든 Mesh 는 GC 대상이 아니므로 직접 해제한다.
            if (_mesh != null)
            {
                Destroy(_mesh);
                _mesh = null;
            }
        }

        /// <summary>Metal 사용 여부와 정점 수 한계 판단에 필요한 정보를 Console 에 남긴다.</summary>
        private void LogGraphicsEnvironment()
        {
            Debug.Log(
                $"[SmokeTest] GraphicsDeviceType={SystemInfo.graphicsDeviceType} " +
                $"| Device={SystemInfo.graphicsDeviceName} " +
                $"| API={SystemInfo.graphicsDeviceVersion} " +
                $"| maxTextureSize={SystemInfo.maxTextureSize} " +
                $"| mode={mode} | points={pointCount}");
        }

        [ContextMenu("Rebuild Mesh")]
        public void Rebuild()
        {
            var filter = GetComponent<MeshFilter>();

            if (_mesh == null)
            {
                _mesh = new Mesh { name = "SmokeTestPointCloud" };
                // 65,535 정점을 넘기면 16bit 인덱스로는 표현할 수 없다.
                // 10만 점 목표를 위해 처음부터 32bit 로 둔다.
                _mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            }
            _mesh.Clear();

            if (mode == RenderMode.Points)
            {
                BuildPoints(_mesh);
            }
            else
            {
                BuildQuads(_mesh);
            }

            // 카메라 프러스텀 컬링은 bounds 로 판단한다.
            // bounds 가 비어 있으면 화면 안에 있어도 그려지지 않는다.
            _mesh.RecalculateBounds();
            filter.sharedMesh = _mesh;

            Debug.Log(
                $"[SmokeTest] mesh rebuilt: mode={mode} " +
                $"vertices={_mesh.vertexCount} bounds={_mesh.bounds}");
        }

        /// <summary>점당 정점 1개 + MeshTopology.Points.</summary>
        private void BuildPoints(Mesh mesh)
        {
            var vertices = new Vector3[pointCount];
            var colors = new Color32[pointCount];
            var indices = new int[pointCount];

            for (int i = 0; i < pointCount; i++)
            {
                vertices[i] = SamplePosition(i);
                colors[i] = SampleColor(i);
                indices[i] = i;   // 0..N-1, 정점 하나가 곧 점 하나
            }

            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetIndices(indices, MeshTopology.Points, 0);
        }

        /// <summary>점당 정점 4개 + 인덱스 6개. 카메라를 향하는 빌보드 사각형.</summary>
        private void BuildQuads(Mesh mesh)
        {
            var cam = Camera.main;

            // 카메라의 right/up 을 로컬 공간으로 변환해 사각형을 화면과 평행하게 만든다.
            Vector3 right = Vector3.right;
            Vector3 up = Vector3.up;
            if (cam != null)
            {
                right = transform.InverseTransformDirection(cam.transform.right);
                up = transform.InverseTransformDirection(cam.transform.up);
            }

            float h = quadSize * 0.5f;
            Vector3 dx = right * h;
            Vector3 dy = up * h;

            var vertices = new Vector3[pointCount * 4];
            var colors = new Color32[pointCount * 4];
            var indices = new int[pointCount * 6];

            for (int i = 0; i < pointCount; i++)
            {
                Vector3 center = SamplePosition(i);
                Color32 c = SampleColor(i);

                int v = i * 4;
                vertices[v + 0] = center - dx - dy;
                vertices[v + 1] = center - dx + dy;
                vertices[v + 2] = center + dx + dy;
                vertices[v + 3] = center + dx - dy;

                colors[v + 0] = c;
                colors[v + 1] = c;
                colors[v + 2] = c;
                colors[v + 3] = c;

                int t = i * 6;
                indices[t + 0] = v + 0;
                indices[t + 1] = v + 1;
                indices[t + 2] = v + 2;
                indices[t + 3] = v + 0;
                indices[t + 4] = v + 2;
                indices[t + 5] = v + 3;
            }

            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetIndices(indices, MeshTopology.Triangles, 0);
        }

        /// <summary>테스트용 결정적 배치. 실제 스캔 생성과 무관하다.</summary>
        private Vector3 SamplePosition(int i)
        {
            int columns = Mathf.CeilToInt(Mathf.Sqrt(pointCount));
            int rows = Mathf.CeilToInt(pointCount / (float)columns);

            int cx = i % columns;
            int cy = i / columns;

            float tx = columns > 1 ? cx / (float)(columns - 1) : 0.5f;
            float ty = rows > 1 ? cy / (float)(rows - 1) : 0.5f;

            return new Vector3(
                (tx - 0.5f) * spread.x,
                (ty - 0.5f) * spread.y,
                0f);
        }

        /// <summary>세 색상이 실제로 구분되는지 보기 위해 점을 3등분한다.</summary>
        private Color32 SampleColor(int i)
        {
            int band = i * 3 / Mathf.Max(1, pointCount);
            switch (band)
            {
                case 0: return colorPass;
                case 1: return colorNear;
                default: return colorFail;
            }
        }
    }
}
