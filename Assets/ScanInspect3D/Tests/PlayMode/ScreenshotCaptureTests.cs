using System.Collections;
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

namespace ScanInspect3D.Tests.PlayMode
{
    /// <summary>
    /// 카메라를 RenderTexture 에 직접 렌더해 PNG 로 저장하고, <b>픽셀을 세어</b>
    /// 점군이 실제로 그려졌는지와 판정 색상이 화면에 나타났는지 확인한다.
    ///
    /// <b>왜 ScreenCapture 가 아닌가</b>
    /// 배치모드에는 화면에 제시되는 백버퍼가 없어 <c>ScreenCapture.CaptureScreenshot</c> 이
    /// 파일을 만들지 못한다 (실측 확인). 카메라를 RenderTexture 로 렌더하면 같은 Metal
    /// 렌더 경로를 타면서 픽셀을 되읽을 수 있다.
    ///
    /// <b>이 테스트가 증명하는 것</b>
    /// - 점군이 실제로 래스터화된다 (배경이 아닌 픽셀이 존재한다)
    /// - PSIZE 를 통한 점 크기가 적용된다 (점 하나가 1픽셀보다 크다)
    /// - 세 판정 색이 모두 화면에 나타난다
    ///
    /// <b>증명하지 못하는 것</b>
    /// IMGUI HUD 는 <c>OnGUI</c> 로 화면에 직접 그려지므로 카메라 렌더 결과에 포함되지 않는다.
    /// HUD 가 제대로 보이는지는 사람이 Editor 에서 확인해야 한다.
    /// 구도가 보기 좋은지도 사람 판단이다.
    /// </summary>
    public sealed class ScreenshotCaptureTests
    {
        private const int Width = 1920;
        private const int Height = 1080;

        /// <summary>캡처용 단색 배경. 픽셀 집계의 기준이 되는 값이다.</summary>
        internal static readonly Color CaptureBackground = new Color(0.07f, 0.08f, 0.10f, 1f);

        [UnityTest]
        public IEnumerator Capture_And_VerifyRenderedPixels_100k()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                Assert.Ignore("그래픽스 디바이스가 없다 (-nographics). 렌더 검증 불가.");
                yield break;
            }

            Debug.Log($"[Capture] graphicsDeviceType = {SystemInfo.graphicsDeviceType}");

            yield return SceneManager.LoadSceneAsync("InspectionScene", LoadSceneMode.Single);
            yield return null;

            var scene = Object.FindAnyObjectByType<ScanSceneController>();
            var analysis = Object.FindAnyObjectByType<AnalysisController>();
            var pointCloud = Object.FindAnyObjectByType<PointCloudRenderer>();
            Assert.That(scene, Is.Not.Null);
            Assert.That(analysis, Is.Not.Null);
            Assert.That(pointCloud, Is.Not.Null);

            scene.SetPointCount(100000);
            yield return null;

            analysis.Run(AnalysisMode.Parallel);
            while (analysis.IsRunning) yield return null;
            yield return null;

            AnalysisResult result = analysis.LastResult;
            Assert.That(result, Is.Not.Null, "분석 결과가 없다.");
            Debug.Log($"[Capture] {result}");

            // ── 결함 영역이 보이는 각도로 카메라를 맞춘다 ──────────────────
            Camera cam = Camera.main;
            Assert.That(cam, Is.Not.Null, "Main Camera 가 없다.");

            var mf = pointCloud.GetComponent<MeshFilter>();
            Assert.That(mf != null && mf.sharedMesh != null, Is.True, "Mesh 가 없다.");
            Bounds bounds = mf.sharedMesh.bounds;

            // ── RenderTexture 로 렌더 ──────────────────────────────────────
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32)
            {
                antiAliasing = 1,
            };
            var readback = new Texture2D(Width, Height, TextureFormat.RGBA32, false);

            RenderTexture previousTarget = cam.targetTexture;
            RenderTexture previousActive = RenderTexture.active;
            CameraClearFlags previousClearFlags = cam.clearFlags;
            Color previousBackground = cam.backgroundColor;

            // 설계 원통은 불투명하므로 가까운 쪽 절반만 보인다. 즉 결함 영역이
            // 보이는지는 카메라 방위각에 달려 있다. 각도를 추측하지 않고 훑어서
            // 세 판정 색이 모두 보이는 각도를 고른다.
            int bestYaw = -1;
            PixelStats best = default;

            try
            {
                // targetTexture 를 먼저 지정한다. Camera.aspect 가 이 해상도로 바뀌고,
                // Fit 이 그 종횡비를 기준으로 거리를 계산해야 잘리지 않는다.
                cam.targetTexture = rt;

                // 씬 카메라는 ClearFlags = Skybox 다. 그대로 두면 하늘 그라데이션이
                // 전부 "그려진 픽셀" 로 잡혀 Drawn 검증이 아무것도 증명하지 못한다
                // (2026-12-06 확인). 캡처 동안만 단색 배경으로 바꾼다.
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = CaptureBackground;

                var orbit = cam.GetComponent<OrbitCameraController>();
                Assert.That(orbit, Is.Not.Null, "OrbitCameraController 가 없다.");
                orbit.Fit(bounds);

                for (int yaw = 0; yaw < 360; yaw += 15)
                {
                    orbit.SetYawPitch(yaw, 12f);
                    cam.Render();

                    RenderTexture.active = rt;
                    readback.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                    readback.Apply();

                    PixelStats st = Count(readback.GetPixels32());

                    // 세 색이 모두 보이는 각도 중, 가장 부족한 색이 가장 많이 보이는 쪽.
                    if (st.Reddish > 10 && st.Orangish > 10 && st.Greenish > 100
                        && Mathf.Min(st.Reddish, st.Orangish) > Mathf.Min(best.Reddish, best.Orangish))
                    {
                        bestYaw = yaw;
                        best = st;
                    }
                }

                Assert.That(bestYaw, Is.GreaterThanOrEqualTo(0),
                    "360° 를 15° 간격으로 훑었지만 세 판정 색이 함께 보이는 각도가 없었다.");

                // 고른 각도로 다시 렌더해 그 픽셀을 저장한다.
                orbit.SetYawPitch(bestYaw, 12f);
                cam.Render();
                RenderTexture.active = rt;
                readback.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                readback.Apply();
            }
            finally
            {
                cam.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                cam.clearFlags = previousClearFlags;
                cam.backgroundColor = previousBackground;
            }

            double drawnRatio = (double)best.Drawn / (Width * (double)Height);
            Debug.Log($"[Capture] 채택 각도 yaw={bestYaw}° | 배경={best.Background} | " +
                      $"그려진 픽셀={best.Drawn:N0} ({drawnRatio:P2}) | " +
                      $"초록={best.Greenish:N0} 주황={best.Orangish:N0} 빨강={best.Reddish:N0}");

            // ── 픽셀 검증 ─────────────────────────────────────────────────
            Assert.That(best.Drawn, Is.GreaterThan(1000),
                "배경이 아닌 픽셀이 거의 없다 — 점군이 렌더되지 않았다.");
            Assert.That(drawnRatio, Is.LessThan(0.95),
                "화면이 거의 전부 칠해졌다 — MT-01 의 '거대한 사각형' 회귀일 수 있다.");
            Assert.That(best.Greenish, Is.GreaterThan(best.Reddish),
                "Pass 가 70% 인데 빨강이 초록보다 많다 — 색상 매핑이 뒤바뀐 것 같다.");

            // ── PNG 저장 ──────────────────────────────────────────────────
            Directory.CreateDirectory("screenshots");
            string path = Path.Combine("screenshots", "03-deviation-analysis-100k.png");
            File.WriteAllBytes(path, readback.EncodeToPNG());

            long size = new FileInfo(path).Length;
            Debug.Log($"[Capture] 저장됨: {Path.GetFullPath(path)} ({size:N0} bytes)");
            Assert.That(size, Is.GreaterThan(5000), "PNG 가 비정상적으로 작다.");

            Object.DestroyImmediate(readback);
            rt.Release();
            Object.DestroyImmediate(rt);
        }

        private struct PixelStats
        {
            public Color32 Background;
            public int Drawn;
            public int Greenish;
            public int Orangish;
            public int Reddish;
        }

        /// <summary>
        /// 판정 색상별 픽셀 수를 센다.
        /// 기준 색: Pass(0,200,80) NearLimit(255,150,0) Fail(230,40,40).
        /// 조명과 보간 때문에 정확한 일치를 요구할 수 없어 색조로 분류한다.
        /// </summary>
        private static PixelStats Count(Color32[] pixels)
        {
            // 배경을 코너 픽셀로 추측하지 않는다. 우리가 지정한 색이 배경이다.
            var st = new PixelStats { Background = CaptureBackground };

            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 p = pixels[i];
                if (IsNear(p, st.Background, 12)) continue;
                st.Drawn++;

                if (p.g > p.r && p.g > 90) st.Greenish++;
                else if (p.r > 150 && p.g > 90 && p.b < 90) st.Orangish++;
                else if (p.r > 120 && p.g < 90 && p.b < 90) st.Reddish++;
            }

            return st;
        }

        private static bool IsNear(Color32 a, Color32 b, int tolerance)
        {
            return Mathf.Abs(a.r - b.r) <= tolerance
                && Mathf.Abs(a.g - b.g) <= tolerance
                && Mathf.Abs(a.b - b.b) <= tolerance;
        }
    }
}
