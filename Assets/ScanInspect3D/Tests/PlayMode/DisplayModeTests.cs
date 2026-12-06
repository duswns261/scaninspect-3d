using System.Collections;
using NUnit.Framework;
using ScanInspect3D.Core.Analysis;
using ScanInspect3D.Runtime.Controllers;
using ScanInspect3D.Runtime.Rendering;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ScanInspect3D.Tests.PlayMode
{
    /// <summary>
    /// 표시 모드(설계 / 실측 / 편차)와 기준 좌표계 표시를 씬에서 확인한다.
    ///
    /// 눈으로 "보인다/안 보인다" 를 확인하는 대신 실제 상태를 읽는다 —
    /// Renderer.enabled, 메시 토폴로지, 정점 색상 배열.
    /// </summary>
    public sealed class DisplayModeTests
    {
        private ScanSceneController _scene;
        private AnalysisController _analysis;
        private PointCloudRenderer _points;
        private DesignCylinderView _cylinder;

        [UnitySetUp]
        public IEnumerator LoadScene()
        {
            yield return SceneManager.LoadSceneAsync("InspectionScene", LoadSceneMode.Single);
            yield return null;

            _scene = Object.FindAnyObjectByType<ScanSceneController>();
            _analysis = Object.FindAnyObjectByType<AnalysisController>();
            _points = Object.FindAnyObjectByType<PointCloudRenderer>();
            _cylinder = Object.FindAnyObjectByType<DesignCylinderView>();

            _scene.SetPointCount(5000);
            yield return null;
        }

        [Test]
        public void DefaultMode_IsDeviation()
        {
            // 기본값이 바뀌면 지금까지 찍어둔 스크린샷과 기대값이 모두 어긋난다.
            Assert.That(_scene.DisplayMode, Is.EqualTo(SceneDisplayMode.Deviation));
        }

        [Test]
        public void ReferenceAxis_IsCreatedAutomatically()
        {
            // 씬 파일에 손으로 넣지 않아도 코드가 만들어야 한다.
            ReferenceAxisView axis = _scene.ReferenceAxis;
            Assert.That(axis, Is.Not.Null, "기준 좌표계 뷰가 만들어지지 않았다.");
            Assert.That(axis.IsVisible, Is.True, "기준 좌표계는 기본적으로 보여야 한다.");

            // 중심축 1 + 링 3개 + 스포크 4 + 눈금. 링만으로도 216 선분이다.
            Assert.That(axis.SegmentCount,
                Is.GreaterThan(ReferenceAxisView.RingSegments * 3),
                "선분 수가 링 3개보다 적다 — 중심축이나 눈금이 빠졌다.");
        }

        [Test]
        public void ReferenceAxis_UsesLineTopologyAndSharesPointCloudFrame()
        {
            ReferenceAxisView axis = _scene.ReferenceAxis;
            Mesh mesh = axis.GetComponent<MeshFilter>().sharedMesh;

            Assert.That(mesh, Is.Not.Null);
            Assert.That(mesh.GetTopology(0), Is.EqualTo(MeshTopology.Lines),
                "선은 Lines 토폴로지로 그려야 한다.");
            Assert.That(mesh.vertexCount, Is.EqualTo(axis.SegmentCount * 2),
                "선분 하나당 정점 2개여야 한다.");
            Assert.That(mesh.colors32.Length, Is.EqualTo(mesh.vertexCount),
                "정점 색상이 비어 있으면 셰이더가 검은 선을 그린다.");

            // 기준선과 점군의 좌표 기준이 어긋나면 기준선이 가리키는 위치가 틀어진다.
            // 행렬을 비트 단위로 비교하는 대신 대표 점의 상(像)을 비교한다.
            foreach (Vector3 probe in new[] { Vector3.zero, Vector3.up, new Vector3(0.5f, 1f, -0.5f) })
            {
                Vector3 a = axis.transform.TransformPoint(probe);
                Vector3 b = _points.transform.TransformPoint(probe);
                Assert.That(Vector3.Distance(a, b), Is.LessThan(1e-5f),
                    $"기준 좌표계와 점군의 변환이 다르다 ({probe} → {a} vs {b}).");
            }
        }

        [Test]
        public void ReferenceAxis_RingRadiusMatchesDesignRadius()
        {
            ReferenceAxisView axis = _scene.ReferenceAxis;
            Mesh mesh = axis.GetComponent<MeshFilter>().sharedMesh;

            // 링 정점은 설계 반지름 위에 있어야 한다. 눈금은 그보다 바깥이고
            // 중심축·스포크는 그보다 안쪽이므로, 최대 반지름은 눈금 끝이 된다.
            float expected = (float)(_scene.RadiusMm / 1000.0);
            int onRing = 0;
            foreach (Vector3 v in mesh.vertices)
            {
                float r = Mathf.Sqrt(v.x * v.x + v.z * v.z);
                if (Mathf.Abs(r - expected) < 1e-4f) onRing++;
            }

            // 링 3개의 정점(각 RingSegments*2)이 모두 설계 반지름 위에 있어야 한다.
            Assert.That(onRing, Is.GreaterThanOrEqualTo(ReferenceAxisView.RingSegments * 6),
                $"설계 반지름 {expected:F3} m 위의 정점이 {onRing}개뿐이다.");
        }

        [Test]
        public void DesignMode_HidesPointsAndShowsCylinder()
        {
            _scene.SetDisplayMode(SceneDisplayMode.Design);

            Assert.That(_points.IsVisible, Is.False, "설계 모드에서는 점군이 보이면 안 된다.");
            Assert.That(_cylinder.IsVisible, Is.True, "설계 모드에서는 기준 배관이 보여야 한다.");
            Assert.That(_scene.ReferenceAxis.IsVisible, Is.True);
        }

        [Test]
        public void ScanMode_ShowsPointsWithoutDesignSurface()
        {
            _scene.SetDisplayMode(SceneDisplayMode.Scan);

            Assert.That(_points.IsVisible, Is.True, "실측 모드에서는 점군이 보여야 한다.");
            Assert.That(_cylinder.IsVisible, Is.False,
                "실측 모드에 설계면이 남아 있으면 '스캐너가 본 것'이 아니다.");
        }

        [Test]
        public void ScanMode_BeforeAnyAnalysis_DoesNotShowRegionColors()
        {
            // 분석을 돌리지 않은 상태의 메시에는 생성 구간 색상(ScanRegion)이 들어 있다.
            // 그것은 "어디에 결함을 심었는지" 를 미리 아는 정보이므로 실측 화면에
            // 남아 있으면 안 된다. 2026-12-06 픽셀 검사에서 실제로 새어 나왔다.
            Assert.That(_analysis.LastResult, Is.Null, "이 검사는 분석 전 상태여야 한다.");

            Color32[] before = _points.GetComponent<MeshFilter>().sharedMesh.colors32;
            Assert.That(Distinct(before), Is.GreaterThan(1),
                "전제 확인: 편차 모드의 초기 메시에는 구간 색상이 여러 가지로 들어 있다.");

            _scene.SetDisplayMode(SceneDisplayMode.Scan);

            Color32[] after = _points.GetComponent<MeshFilter>().sharedMesh.colors32;
            Assert.That(Distinct(after), Is.EqualTo(1),
                "실측 모드인데 색이 여러 가지다 — 구간 색상이 그대로 남았다.");
            Assert.That(after[0].r, Is.EqualTo(_scene.RawScanColor.r));
            Assert.That(after[0].g, Is.EqualTo(_scene.RawScanColor.g));
            Assert.That(after[0].b, Is.EqualTo(_scene.RawScanColor.b));
        }

        [UnityTest]
        public IEnumerator ScanMode_PaintsFlatColorEvenWhenResultExists()
        {
            // 편차 모드에서 분석을 돌려 결과를 만들어 둔 뒤 실측 모드로 넘긴다.
            yield return Run(AnalysisMode.Sequential);
            Assert.That(_analysis.LastResult.FailCount, Is.GreaterThan(0),
                "이 검사는 불합격 점이 있어야 의미가 있다.");

            Color32[] deviation = _points.GetComponent<MeshFilter>().sharedMesh.colors32;
            Assert.That(Distinct(deviation), Is.GreaterThan(1),
                "편차 모드인데 색이 한 가지뿐이다.");

            _scene.SetDisplayMode(SceneDisplayMode.Scan);
            yield return null;

            Color32[] scan = _points.GetComponent<MeshFilter>().sharedMesh.colors32;
            Assert.That(scan.Length, Is.EqualTo(deviation.Length));
            Assert.That(Distinct(scan), Is.EqualTo(1),
                "실측 모드인데 색이 여러 가지다 — 판정이 색으로 새어 나갔다.");

            Color32 raw = _scene.RawScanColor;
            Assert.That(scan[0].r, Is.EqualTo(raw.r));
            Assert.That(scan[0].g, Is.EqualTo(raw.g));
            Assert.That(scan[0].b, Is.EqualTo(raw.b));
        }

        [UnityTest]
        public IEnumerator Cycle_ReturnsToStartAfterThreeSteps()
        {
            SceneDisplayMode start = _scene.DisplayMode;

            _scene.CycleDisplayMode();
            Assert.That(_scene.DisplayMode, Is.Not.EqualTo(start));
            _scene.CycleDisplayMode();
            _scene.CycleDisplayMode();
            yield return null;

            Assert.That(_scene.DisplayMode, Is.EqualTo(start),
                "세 번 넘기면 처음 모드로 돌아와야 한다.");
        }

        [UnityTest]
        public IEnumerator ReturningToDeviation_RestoresJudgementColors()
        {
            yield return Run(AnalysisMode.Sequential);
            Color32[] before = _points.GetComponent<MeshFilter>().sharedMesh.colors32;
            int distinctBefore = Distinct(before);

            _scene.SetDisplayMode(SceneDisplayMode.Scan);
            yield return null;
            _scene.SetDisplayMode(SceneDisplayMode.Deviation);
            yield return null;

            Color32[] after = _points.GetComponent<MeshFilter>().sharedMesh.colors32;
            Assert.That(Distinct(after), Is.EqualTo(distinctBefore),
                "편차 모드로 돌아왔는데 판정 색이 복원되지 않았다.");

            // 거리를 다시 계산하지 않고 색만 다시 칠해야 한다.
            Assert.That(_analysis.LastResult, Is.Not.Null,
                "표시 모드 전환만으로 분석 결과가 날아갔다.");
        }

        [Test]
        public void PointCountChange_RebuildsAxisWithSameDimensions()
        {
            int before = _scene.ReferenceAxis.SegmentCount;
            _scene.SetPointCount(1000);

            Assert.That(_scene.ReferenceAxis.SegmentCount, Is.EqualTo(before),
                "설계 치수가 그대로면 기준선도 그대로여야 한다.");
        }

        private static int Distinct(Color32[] colors)
        {
            var set = new System.Collections.Generic.HashSet<uint>();
            foreach (Color32 c in colors)
                set.Add((uint)(c.r << 16 | c.g << 8 | c.b));
            return set.Count;
        }

        private IEnumerator Run(AnalysisMode mode)
        {
            _analysis.Run(mode);
            float deadline = Time.realtimeSinceStartup + 120f;
            while (_analysis.IsRunning)
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("분석이 끝나지 않았다.");
                yield return null;
            }
            yield return null;
            Assert.That(_analysis.LastError, Is.Null.Or.Empty, "에러: " + _analysis.LastError);
        }
    }
}
