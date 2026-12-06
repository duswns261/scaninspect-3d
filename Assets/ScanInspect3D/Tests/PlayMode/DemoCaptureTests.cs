using System.Collections;
using System.Diagnostics;
using System.IO;
using NUnit.Framework;
using ScanInspect3D.Core.Analysis;
using ScanInspect3D.Runtime.CameraControl;
using ScanInspect3D.Runtime.Controllers;
using ScanInspect3D.Runtime.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Debug = UnityEngine.Debug;

namespace ScanInspect3D.Tests.PlayMode
{
    /// <summary>
    /// 시연 순서(설계 → 실측 → 편차 → 설치 오차 → 정합 → 부호 편차)를 그대로 재생하면서
    /// 각 단계를 PNG 로 남기고, <b>픽셀을 세어</b> 각 화면이 주장하는 내용과 맞는지 본다.
    ///
    /// 스크린샷 생성과 검증을 한 테스트에 묶은 이유: 검증 없이 저장하면 "그림은 나왔지만
    /// 틀린 그림" 을 포트폴리오에 넣게 된다. 반대로 검증만 하면 사람이 볼 것이 남지 않는다.
    ///
    /// <b>증명하지 못하는 것</b>: 구도가 보기 좋은지, IMGUI HUD 가 제대로 보이는지.
    /// HUD 는 OnGUI 로 백버퍼에 직접 그려지므로 카메라 렌더 결과에 들어오지 않는다.
    /// </summary>
    public sealed class DemoCaptureTests
    {
        private const int Width = 1600;
        private const int Height = 900;

        // ScreenshotCaptureTests 의 각도 훑기에서 세 판정 색이 함께 보이던 방위각.
        private const float Yaw = 150f;
        private const float Pitch = 12f;

        private ScanSceneController _scene;
        private AnalysisController _analysis;
        private PointCloudRenderer _points;
        private Camera _cam;
        private OrbitCameraController _orbit;

        private RenderTexture _rt;
        private Texture2D _readback;

        private CameraClearFlags _previousClearFlags;
        private Color _previousBackground;

        // 씬 카메라는 ClearFlags = Skybox 다. 그 상태로 픽셀을 세면 하늘
        // 그라데이션이 전부 "그려진 픽셀"로 잡혀 색 집계가 무의미해진다
        // (2026-12-06: 설계 모드에서 파랑 603,979 픽셀이 집계됐는데 기준선이
        //  아니라 하늘이었다). 캡처 동안만 단색 배경으로 바꾼다.
        private static readonly Color CaptureBackground = new Color(0.07f, 0.08f, 0.10f, 1f);

        [UnitySetUp]
        public IEnumerator Setup()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("그래픽스 디바이스가 없다 (-nographics). 렌더 검증 불가.");

            yield return SceneManager.LoadSceneAsync("InspectionScene", LoadSceneMode.Single);
            yield return null;

            _scene = Object.FindAnyObjectByType<ScanSceneController>();
            _analysis = Object.FindAnyObjectByType<AnalysisController>();
            _points = Object.FindAnyObjectByType<PointCloudRenderer>();
            _cam = Camera.main;
            _orbit = _cam.GetComponent<OrbitCameraController>();

            Assert.That(_scene, Is.Not.Null);
            Assert.That(_analysis, Is.Not.Null);
            Assert.That(_orbit, Is.Not.Null);

            _rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            _readback = new Texture2D(Width, Height, TextureFormat.RGBA32, false);

            // targetTexture 를 먼저 지정해야 Camera.aspect 가 이 해상도로 바뀌고,
            // Fit 이 그 종횡비로 거리를 계산한다. 순서가 바뀌면 화면이 잘린다.
            _cam.targetTexture = _rt;

            _previousClearFlags = _cam.clearFlags;
            _previousBackground = _cam.backgroundColor;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = CaptureBackground;

            yield return null;
        }

        [TearDown]
        public void Teardown()
        {
            if (_cam != null)
            {
                _cam.targetTexture = null;
                _cam.clearFlags = _previousClearFlags;
                _cam.backgroundColor = _previousBackground;
            }
            RenderTexture.active = null;
            if (_readback != null) Object.DestroyImmediate(_readback);
            if (_rt != null) { _rt.Release(); Object.DestroyImmediate(_rt); }
        }

        [UnityTest]
        public IEnumerator Capture_DemoSequence()
        {
            _scene.SetPointCount(100_000);
            yield return null;

            // ── ① 설계 ────────────────────────────────────────────────────
            _scene.SetDisplayMode(SceneDisplayMode.Design);
            yield return null;
            Shot shotDesign = Capture("05-mode-1-design.png");

            // ── ② 실측 ────────────────────────────────────────────────────
            _scene.SetDisplayMode(SceneDisplayMode.Scan);
            yield return null;
            Shot shotScan = Capture("06-mode-2-scan.png");

            // ── ③ 편차 ────────────────────────────────────────────────────
            _scene.SetDisplayMode(SceneDisplayMode.Deviation);
            yield return null;
            yield return RunAnalysis(AnalysisMode.Parallel);
            Shot shotDeviation = Capture("07-mode-3-deviation.png");
            int baselineFail = _analysis.LastResult.FailCount;

            // ── ④ 설치 오차 적용 → 멀쩡한 배관이 대량 불합격 ──────────────
            _scene.SetMisalignmentEnabled(true);
            yield return null;
            yield return RunAnalysis(AnalysisMode.Parallel);
            Shot shotMisaligned = Capture("08-misaligned-before-registration.png");
            int misalignedFail = _analysis.LastResult.FailCount;

            // ── ⑤ 정합 적용 → 원래 결함만 남음 ──────────────────────────
            _analysis.SetRegistrationEnabled(true);
            yield return RunAnalysis(AnalysisMode.Parallel);
            Shot shotAligned = Capture("09-after-registration.png");
            int alignedFail = _analysis.LastResult.FailCount;

            // ── ⑥ 부호 편차 색상 ────────────────────────────────────────
            _analysis.SetColorMode(DeviationColorMode.SignedDeviation);
            yield return null;
            Shot shotSigned = Capture("10-signed-deviation.png");

            // 원상 복구 — 뒤따르는 테스트의 전제를 흔들지 않는다.
            _analysis.SetColorMode(DeviationColorMode.Classification);
            _analysis.SetRegistrationEnabled(false);
            _scene.SetMisalignmentEnabled(false);
            yield return null;

            // ── 픽셀 검증 ────────────────────────────────────────────────
            const double pixelTotal = Width * (double)Height;
            // ① 설계 모드에는 점이 없으므로 판정 색이 화면에 없어야 한다.
            Assert.That(shotDesign.Greenish, Is.LessThan(shotDeviation.Greenish / 10),
                $"설계 모드에 합격 색이 남아 있다 (설계 {shotDesign.Greenish}, 편차 {shotDeviation.Greenish}).");
            Assert.That(shotDesign.Reddish, Is.LessThan(100),
                $"설계 모드에 불합격 색이 {shotDesign.Reddish} 픽셀 보인다.");
            // 기준 좌표계는 모든 모드에 남아야 한다.
            //
            // ⚠️ 한때 이 자리에서 Bluish 를 셌다. 그런데 설계 원통 자체가 연한
            // 청회색이라 그 수(177,088)는 거의 전부 원통이었고, 기준선을 전부
            // 지워도 통과하는 무의미한 단정이었다 (2026-12-06 확인).
            // 원통과 섞이지 않는 전용 색조로 센다.
            Assert.That(shotDesign.Cyanish, Is.GreaterThan(500),
                $"설계 모드에 기준 좌표계 선이 보이지 않는다 (전용 색조 {shotDesign.Cyanish} 픽셀).");
            Assert.That(shotDeviation.Cyanish, Is.GreaterThan(500),
                $"편차 모드에 기준 좌표계 선이 없다 (전용 색조 {shotDeviation.Cyanish} 픽셀). " +
                "기준이 화면에 없으면 편차 색은 근거 없는 주장이다.");
            Assert.That(shotDesign.Drawn, Is.LessThan(pixelTotal * 0.95),
                "설계 모드에서 화면이 거의 전부 칠해졌다.");

            // ② 실측 모드는 판정 색이 없고, 점은 그려진다.
            Assert.That(shotScan.Drawn, Is.GreaterThan(10_000),
                "실측 모드인데 그려진 픽셀이 거의 없다 — 점군이 숨겨져 있다.");
            Assert.That(shotScan.Reddish, Is.LessThan(100),
                $"실측 모드에 불합격 색이 {shotScan.Reddish} 픽셀 새어 나왔다.");
            Assert.That(shotScan.Greenish, Is.LessThan(shotDeviation.Greenish / 10),
                "실측 모드에 합격 색이 새어 나왔다.");

            // ③ 편차 모드는 세 판정 색이 모두 보인다.
            Assert.That(shotDeviation.Greenish, Is.GreaterThan(1000), "편차 모드에 합격 색이 없다.");
            Assert.That(shotDeviation.Reddish, Is.GreaterThan(100), "편차 모드에 불합격 색이 없다.");
            Assert.That(shotDeviation.Greenish, Is.GreaterThan(shotDeviation.Reddish),
                "합격이 다수인데 빨강이 초록보다 많다.");

            // ④ 설치 오차 화면은 빨강이 압도적이어야 한다.
            Assert.That(misalignedFail, Is.GreaterThan(baselineFail * 3),
                $"설치 오차로 불합격이 늘지 않았다 ({baselineFail} → {misalignedFail}).");
            Assert.That(shotMisaligned.Reddish, Is.GreaterThan(shotDeviation.Reddish * 3),
                $"설치 오차 화면의 빨강이 늘지 않았다 " +
                $"({shotDeviation.Reddish} → {shotMisaligned.Reddish}).");

            // ⑤ 정합 후에는 빨강이 다시 줄어야 한다.
            Assert.That(alignedFail, Is.LessThan(misalignedFail / 2),
                $"정합 후 불합격이 줄지 않았다 ({misalignedFail} → {alignedFail}).");
            Assert.That(shotAligned.Reddish, Is.LessThan(shotMisaligned.Reddish / 2),
                $"정합 후 화면의 빨강이 줄지 않았다 " +
                $"({shotMisaligned.Reddish} → {shotAligned.Reddish}).");

            // ⑥ 부호 색상은 판정 색(초록/주황)을 쓰지 않는다.
            Assert.That(shotSigned.Greenish, Is.LessThan(shotDeviation.Greenish / 5),
                "부호 색상 모드인데 판정 초록이 그대로 남아 있다.");

            Debug.Log(
                $"[Demo] 설계 drawn={shotDesign.Drawn:N0} cyan={shotDesign.Cyanish:N0} | " +
                $"실측 drawn={shotScan.Drawn:N0} | " +
                $"편차 green={shotDeviation.Greenish:N0} red={shotDeviation.Reddish:N0} " +
                $"cyan={shotDeviation.Cyanish:N0} fail={baselineFail:N0} | " +
                $"오차 red={shotMisaligned.Reddish:N0} fail={misalignedFail:N0} | " +
                $"정합 red={shotAligned.Reddish:N0} fail={alignedFail:N0}");
        }

        [UnityTest]
        public IEnumerator ReferenceFrame_ChangesPixels_EvenBehindOpaqueGeometry()
        {
            // 색조 분류에 기대지 않고, 기준선을 껐다 켠 두 렌더를 직접 비교한다.
            // 중심축은 배관 내부에 있어 일반 깊이 테스트로는 한 픽셀도 바뀌지 않는다 —
            // 오버레이 셰이더(ZTest Always)가 실제로 동작하는지는 이 비교로만 확인된다.
            _scene.SetDisplayMode(SceneDisplayMode.Design);
            yield return null;

            ReferenceAxisView axis = _scene.ReferenceAxis;
            Assert.That(axis, Is.Not.Null);

            axis.SetVisible(false);
            yield return null;
            Color32[] without = RenderToArray();

            axis.SetVisible(true);
            yield return null;
            Color32[] with = RenderToArray();

            int changed = 0;
            for (int i = 0; i < with.Length; i++)
                if (!IsNear(with[i], without[i], 8)) changed++;

            Debug.Log($"[Demo] 기준선 on/off 로 달라진 픽셀 = {changed:N0}");
            Assert.That(changed, Is.GreaterThan(1000),
                $"기준선을 켜도 화면이 거의 그대로다 ({changed} 픽셀) — 형상에 가려지고 있다.");
        }

        [UnityTest]
        public IEnumerator Capture_OneMillionPoints()
        {
            var sw = Stopwatch.StartNew();
            _scene.SetPointCount(1_000_000);
            sw.Stop();
            yield return null;

            // 32bit 인덱스를 쓰기 때문에 65,535 한계를 넘을 수 있다.
            Assert.That(_points.PointCount, Is.EqualTo(1_000_000));
            Mesh mesh = _points.GetComponent<MeshFilter>().sharedMesh;
            Assert.That(mesh.vertexCount, Is.EqualTo(1_000_000),
                "메시 정점이 100만 개가 아니다 — 인덱스 포맷이 16bit 로 떨어졌을 수 있다.");
            Assert.That(mesh.indexFormat, Is.EqualTo(IndexFormat.UInt32));

            yield return RunAnalysis(AnalysisMode.Parallel);
            AnalysisResult result = _analysis.LastResult;
            Assert.That(result.Count, Is.EqualTo(1_000_000));

            Shot shot = Capture("11-one-million-points.png");

            Assert.That(shot.Drawn, Is.GreaterThan(10_000),
                "100만 점인데 그려진 픽셀이 거의 없다.");
            Assert.That(shot.Greenish, Is.GreaterThan(shot.Reddish),
                "100만 점에서 색상 매핑이 뒤바뀌었다.");

            // 측정값은 기록만 한다. 기준선을 임의로 정해 통과/실패를 가르지 않는다.
            Debug.Log($"[Demo] 100만 점 | 생성+업로드={sw.Elapsed.TotalMilliseconds:F1}ms | " +
                      $"Core compute={_analysis.LastComputeMs:F2}ms | " +
                      $"색상 반영={_analysis.LastApplyMs:F2}ms | " +
                      $"그려진 픽셀={shot.Drawn:N0} | {result}");

            _scene.SetPointCount(1_000);
            yield return null;
        }

        // ── 보조 ────────────────────────────────────────────────────────────

        private Shot Capture(string fileName)
        {
            Mesh mesh = _points.GetComponent<MeshFilter>().sharedMesh;

            // 설계 모드에서는 점군 메시가 비어 있지 않지만 숨겨져 있다. 구도는
            // 모든 모드에서 같아야 비교가 되므로 항상 같은 bounds 로 맞춘다.
            _orbit.Fit(mesh != null && mesh.vertexCount > 0
                ? mesh.bounds
                : new Bounds(new Vector3(0f, 1f, 0f), new Vector3(1f, 2f, 1f)));
            _orbit.SetYawPitch(Yaw, Pitch);

            _cam.Render();

            RenderTexture previousActive = RenderTexture.active;
            try
            {
                RenderTexture.active = _rt;
                _readback.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                _readback.Apply();
            }
            finally
            {
                RenderTexture.active = previousActive;
            }

            Shot shot = Count(_readback.GetPixels32());

            Directory.CreateDirectory("screenshots");
            string path = Path.Combine("screenshots", fileName);
            File.WriteAllBytes(path, _readback.EncodeToPNG());
            Assert.That(new FileInfo(path).Length, Is.GreaterThan(5000),
                $"{fileName} 이 비정상적으로 작다.");

            return shot;
        }

        /// <summary>현재 구도로 한 장 렌더해 픽셀 배열만 돌려준다. 파일은 남기지 않는다.</summary>
        private Color32[] RenderToArray()
        {
            Mesh mesh = _points.GetComponent<MeshFilter>().sharedMesh;
            _orbit.Fit(mesh != null && mesh.vertexCount > 0
                ? mesh.bounds
                : new Bounds(new Vector3(0f, 1f, 0f), new Vector3(1f, 2f, 1f)));
            _orbit.SetYawPitch(Yaw, Pitch);
            _cam.Render();

            RenderTexture previousActive = RenderTexture.active;
            try
            {
                RenderTexture.active = _rt;
                _readback.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                _readback.Apply();
            }
            finally
            {
                RenderTexture.active = previousActive;
            }

            return _readback.GetPixels32();
        }

        private IEnumerator RunAnalysis(AnalysisMode mode)
        {
            _analysis.Run(mode);
            float deadline = Time.realtimeSinceStartup + 180f;
            while (_analysis.IsRunning)
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("분석이 끝나지 않았다.");
                yield return null;
            }
            yield return null;
            Assert.That(_analysis.LastError, Is.Null.Or.Empty, "에러: " + _analysis.LastError);
            Assert.That(_analysis.LastResult, Is.Not.Null);
        }

        private struct Shot
        {
            public Color32 Background;
            public int Drawn;
            public int Greenish;
            public int Orangish;
            public int Reddish;
            public int Bluish;
            public int Cyanish;
        }

        /// <summary>
        /// 색조별 픽셀 수. 기준 색: 합격(0,200,80) 경고(255,150,0) 불합격(230,40,40),
        /// 기준 좌표계(파랑 계열). 분기 순서가 분류를 결정하므로 순서를 바꾸면 수가 달라진다.
        /// </summary>
        private static Shot Count(Color32[] pixels)
        {
            // 배경을 코너 픽셀로 추측하지 않는다. 우리가 지정한 색이 배경이다.
            Color32 background = CaptureBackground;
            var shot = new Shot { Background = background };

            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 p = pixels[i];
                if (IsNear(p, background, 12)) continue;
                shot.Drawn++;

                // 기준 좌표계 전용 색조를 먼저 걸러낸다. 설계 원통은 하늘빛을 받아
                // 연한 청회색(대략 154,165,185)으로 나오므로 r < 80 에 걸리지 않는다.
                // 분기 순서가 분류를 결정하므로 이 순서를 바꾸면 수가 달라진다.
                if (p.r < 80 && p.g > 140 && p.b > 180) shot.Cyanish++;
                else if (p.g > p.r && p.g > 90 && p.g > p.b) shot.Greenish++;
                else if (p.b > p.r + 20 && p.b > 90) shot.Bluish++;
                else if (p.r > 150 && p.g > 90 && p.b < 90) shot.Orangish++;
                else if (p.r > 120 && p.g < 90 && p.b < 90) shot.Reddish++;
            }

            return shot;
        }

        private static bool IsNear(Color32 a, Color32 b, int tolerance)
        {
            return Mathf.Abs(a.r - b.r) <= tolerance
                && Mathf.Abs(a.g - b.g) <= tolerance
                && Mathf.Abs(a.b - b.b) <= tolerance;
        }
    }
}
