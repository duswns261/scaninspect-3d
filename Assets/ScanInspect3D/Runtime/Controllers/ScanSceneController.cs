using ScanInspect3D.Core.Geometry;
using ScanInspect3D.Core.Models;
using ScanInspect3D.Core.Sampling;
using ScanInspect3D.Runtime.CameraControl;
using ScanInspect3D.Runtime.Rendering;
using UnityEngine;

namespace ScanInspect3D.Runtime.Controllers
{
    /// <summary>
    /// STEP 02 의 씬 조립 담당. Core 가 만든 점군을 Unity 좌표로 바꿔 렌더러에 넘긴다.
    ///
    /// <b>이 클래스가 Core 와 Unity 의 경계다.</b>
    /// - Core: mm, double, UnityEngine 비의존
    /// - Runtime: m, float, Unity API
    /// 단위 변환은 여기서 <b>단 한 번</b> 일어나고, 이후로는 다시 계산하지 않는다.
    ///
    /// ⚠️ 현재 색상은 <b>생성 구간</b>(ScanRegion)으로 칠한다.
    /// 실제 거리를 계산해서 판정한 결과가 아니다. 그것은 STEP 03 에서 추가한다.
    /// </summary>
    public sealed class ScanSceneController : MonoBehaviour
    {
        [Header("설계 파라미터 (mm)")]
        [SerializeField, Min(0.0001f)] private double radiusMm = 500.0;
        [SerializeField, Min(0.0001f)] private double lengthMm = 2000.0;

        [Header("점군 생성")]
        [SerializeField, Min(1)] private int pointCount = 1000;
        [SerializeField] private int seed = 20261206;

        [Header("씬 참조")]
        [SerializeField] private PointCloudRenderer pointCloudRenderer;
        [SerializeField] private DesignCylinderView designCylinder;
        [SerializeField] private OrbitCameraController orbitCamera;

        [Header("구간 색상 (STEP 03 에서 실제 편차 기준으로 대체됨)")]
        [SerializeField] private Color32 colorNominal = new Color32(0, 200, 80, 255);
        [SerializeField] private Color32 colorNear = new Color32(255, 150, 0, 255);
        [SerializeField] private Color32 colorOut = new Color32(230, 40, 40, 255);

        private CylinderSurface _surface;
        private ScanPoint[] _points;

        /// <summary>현재 생성된 점군 (mm, Core 좌표). 분석의 입력이 된다.</summary>
        public ScanPoint[] Points => _points;

        /// <summary>설계 반지름 (mm). 분석도 같은 값을 써야 한다.</summary>
        public double RadiusMm => radiusMm;

        /// <summary>설계 길이 (mm).</summary>
        public double LengthMm => lengthMm;

        /// <summary>점군이 다시 생성될 때 알린다. 분석 결과를 무효화하는 데 쓴다.</summary>
        public event System.Action PointsRegenerated;

        private void Start()
        {
            Regenerate();

            if (orbitCamera != null)
            {
                // 원통 중심을 바라보게 한다.
                float centerY = (float)(lengthMm / 2000.0);
                orbitCamera.SetPivot(new Vector3(0f, centerY, 0f));
                orbitCamera.Fit();
            }
        }

        private void Update()
        {
            // 설계 원통 표시 토글. 원통 안쪽 점이 가려지는지 확인할 때 쓴다.
            if (Input.GetKeyDown(KeyCode.C) && designCylinder != null)
            {
                designCylinder.SetVisible(!designCylinder.IsVisible);
            }

            // 점 개수를 바꿔가며 확인 (1천 → 1만 → 10만)
            if (Input.GetKeyDown(KeyCode.Alpha1)) SetPointCount(1_000);
            if (Input.GetKeyDown(KeyCode.Alpha2)) SetPointCount(10_000);
            if (Input.GetKeyDown(KeyCode.Alpha3)) SetPointCount(100_000);
        }

        public void SetPointCount(int count)
        {
            pointCount = Mathf.Max(1, count);
            Regenerate();
        }

        /// <summary>점군을 다시 생성해 화면에 반영한다.</summary>
        [ContextMenu("Regenerate")]
        public void Regenerate()
        {
            _surface = new CylinderSurface(radiusMm, lengthMm);

            var options = new ScanGenerationOptions { Seed = seed };
            var generator = new ScanPointGenerator(_surface, options);

            var sw = System.Diagnostics.Stopwatch.StartNew();
            _points = generator.Generate(pointCount);
            sw.Stop();
            double generateMs = sw.Elapsed.TotalMilliseconds;

            if (designCylinder != null) designCylinder.Apply();

            if (pointCloudRenderer == null)
            {
                Debug.LogWarning("[ScanScene] PointCloudRenderer 가 연결되지 않았습니다.");
                return;
            }

            sw.Restart();
            var positions = new Vector3[_points.Length];
            var colors = new Color32[_points.Length];

            for (int i = 0; i < _points.Length; i++)
            {
                Point3D p = _points[i].Position;

                // ★ mm → m 변환은 여기 한 곳에서만 일어난다.
                positions[i] = new Vector3(
                    (float)(p.X / 1000.0),
                    (float)(p.Y / 1000.0),
                    (float)(p.Z / 1000.0));

                colors[i] = ColorOf(_points[i].Region);
            }

            pointCloudRenderer.SetPoints(positions, colors);
            sw.Stop();

            Debug.Log(
                $"[ScanScene] {_points.Length:N0} points | surface={_surface} | seed={seed} | " +
                $"generate={generateMs:F1}ms upload={sw.Elapsed.TotalMilliseconds:F1}ms " +
                $"(구간 색상 — 실제 편차 계산 아님)");

            PointsRegenerated?.Invoke();
        }

        private Color32 ColorOf(ScanRegion region)
        {
            switch (region)
            {
                case ScanRegion.NearTolerance: return colorNear;
                case ScanRegion.OutOfTolerance: return colorOut;
                default: return colorNominal;
            }
        }
    }
}
