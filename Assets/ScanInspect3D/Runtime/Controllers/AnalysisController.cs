using System;
using System.Diagnostics;
using System.Threading.Tasks;
using ScanInspect3D.Core.Analysis;
using ScanInspect3D.Core.Geometry;
using ScanInspect3D.Core.Models;
using ScanInspect3D.Runtime.Rendering;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace ScanInspect3D.Runtime.Controllers
{
    /// <summary>
    /// 편차 분석 실행과 결과 반영을 담당한다.
    ///
    /// <b>스레드 경계</b>
    /// <code>
    ///   Main Thread   : 입력 스냅샷 생성
    ///        ↓ Task.Run
    ///   Worker Thread : Core 연산만 (Unity API 절대 금지)
    ///        ↓ await 복귀
    ///   Main Thread   : Mesh 색상과 HUD 갱신
    /// </code>
    ///
    /// Unity API 는 메인 스레드에서만 호출할 수 있다.
    /// worker 에서 <c>mesh.colors32</c> 에 쓰면 예외가 나거나 에디터가 죽는다.
    /// Core 가 UnityEngine 을 참조하지 않도록 asmdef 로 막아둔 것이
    /// 여기서 실질적인 안전장치가 된다 — 실수로도 worker 에서 Unity API 를 부를 수 없다.
    ///
    /// Unity 의 SynchronizationContext 덕분에 메인 스레드에서 시작한 await 는
    /// 메인 스레드로 복귀한다. 그 전제를 <see cref="_mainThreadId"/> 로 실제 확인한다.
    /// </summary>
    public sealed class AnalysisController : MonoBehaviour
    {
        // Inspector 직렬화는 float 로 한다. Unity 의 Min/Range 속성은 int·float 에만
        // 적용되므로 double 필드에 붙이면 슬라이더가 그려지지 않는다.
        // Core 로 넘길 때 한 번만 double 로 올린다 (단일 변환 경계).
        [Header("공차")]
        [SerializeField, Min(0.0001f)] private float toleranceMm = 5.0f;
        [SerializeField, Range(0.1f, 1f)] private float warnFactor = 0.8f;

        [Header("씬 참조")]
        [SerializeField] private ScanSceneController scanScene;
        [SerializeField] private PointCloudRenderer pointCloudRenderer;

        [Header("판정 색상")]
        [SerializeField] private Color32 colorPass = new Color32(0, 200, 80, 255);
        [SerializeField] private Color32 colorNear = new Color32(255, 150, 0, 255);
        [SerializeField] private Color32 colorFail = new Color32(230, 40, 40, 255);

        /// <summary>분석이 진행 중인가. 중복 실행을 막는다.</summary>
        public bool IsRunning { get; private set; }

        /// <summary>마지막 분석 결과. 아직 없으면 null.</summary>
        public AnalysisResult LastResult { get; private set; }

        /// <summary>마지막 Core 연산 소요 시간 (ms). 렌더링·변환 시간은 포함하지 않는다.</summary>
        public double LastComputeMs { get; private set; }

        /// <summary>마지막 색상 반영 소요 시간 (ms).</summary>
        public double LastApplyMs { get; private set; }

        public string LastError { get; private set; }

        private int _mainThreadId;
        private bool _alive;

        private void Awake()
        {
            _mainThreadId = System.Threading.Thread.CurrentThread.ManagedThreadId;
            _alive = true;
        }

        // 씬 전환이나 종료 후에 결과를 반영하려 하면 안 된다.
        private void OnDisable() => _alive = false;
        private void OnEnable() => _alive = true;
        private void OnDestroy()
        {
            _alive = false;
            OnDestroyInternal();
        }

        public ToleranceSpec CurrentTolerance => new ToleranceSpec(toleranceMm, warnFactor);

        // 점군이 다시 생성되면 이전 결과는 점 개수조차 맞지 않을 수 있다.
        // 그대로 두면 HUD 가 옛 통계를 보여주고, 재분류가 길이 불일치 색상 배열을 만든다.
        private void Start()
        {
            if (scanScene != null) scanScene.PointsRegenerated += InvalidateResult;
        }

        private void OnDestroyInternal()
        {
            if (scanScene != null) scanScene.PointsRegenerated -= InvalidateResult;
        }

        private void InvalidateResult()
        {
            LastResult = null;
            LastComputeMs = 0.0;
            LastApplyMs = 0.0;
        }

        /// <summary>분석을 시작한다. 이미 실행 중이면 무시한다.</summary>
        public async void Run(AnalysisMode mode)
        {
            if (IsRunning)
            {
                Debug.LogWarning("[Analysis] 이미 실행 중입니다. 중복 실행을 무시합니다.");
                return;
            }

            if (scanScene == null || scanScene.Points == null || scanScene.Points.Length == 0)
            {
                LastError = "점군이 없습니다. 먼저 생성하세요.";
                Debug.LogWarning("[Analysis] " + LastError);
                return;
            }

            IsRunning = true;
            LastError = null;

            try
            {
                // ── 메인 스레드: 입력 스냅샷 ────────────────────────────────
                // worker 가 도는 동안 사용자가 점군을 다시 생성할 수 있다.
                // 복사본을 넘겨야 분석 입력이 도중에 바뀌지 않는다.
                var source = scanScene.Points;
                var snapshot = new Point3D[source.Length];
                for (int i = 0; i < source.Length; i++) snapshot[i] = source[i].Position;

                var surface = new CylinderSurface(scanScene.RadiusMm, scanScene.LengthMm);
                var tolerance = CurrentTolerance;
                var analyzer = new DeviationAnalyzer(surface);

                // ── Worker 스레드: 순수 계산 ───────────────────────────────
                var sw = Stopwatch.StartNew();
                AnalysisResult result = await Task.Run(() =>
                    analyzer.Analyze(snapshot, tolerance, mode));
                sw.Stop();

                // ── 메인 스레드 복귀 확인 ──────────────────────────────────
                if (System.Threading.Thread.CurrentThread.ManagedThreadId != _mainThreadId)
                {
                    LastError = "메인 스레드로 복귀하지 못했습니다. Unity API 호출을 중단합니다.";
                    Debug.LogError("[Analysis] " + LastError);
                    return;
                }

                // 씬이 이미 내려갔으면 반영하지 않는다.
                if (!_alive || this == null) return;

                LastComputeMs = sw.Elapsed.TotalMilliseconds;
                LastResult = result;

                ApplyColors(result);

                Debug.Log($"[Analysis] {result} | compute={LastComputeMs:F2}ms " +
                          $"apply={LastApplyMs:F2}ms");
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                Debug.LogError($"[Analysis] 실패: {ex}");
            }
            finally
            {
                IsRunning = false;
            }
        }

        /// <summary>
        /// 거리를 다시 계산하지 않고 현재 공차로 재분류한다.
        /// 공차만 바뀐 경우 이 경로가 훨씬 싸다.
        /// </summary>
        public void Reclassify()
        {
            if (LastResult == null || IsRunning) return;

            var analyzer = new DeviationAnalyzer(
                new CylinderSurface(scanScene.RadiusMm, scanScene.LengthMm));

            LastResult = analyzer.Reclassify(LastResult, CurrentTolerance);
            ApplyColors(LastResult);
            Debug.Log($"[Analysis] 재분류 (거리 재계산 없음) | {LastResult}");
        }

        /// <summary>
        /// 판정 결과를 정점 색상에 반영한다. <b>메인 스레드 전용.</b>
        /// 좌표는 건드리지 않고 색상 배열만 교체한다 — Vertex Color 를 쓰는 이유.
        /// </summary>
        private void ApplyColors(AnalysisResult result)
        {
            if (pointCloudRenderer == null) return;

            var sw = Stopwatch.StartNew();
            var colors = new Color32[result.Count];

            for (int i = 0; i < colors.Length; i++)
            {
                switch (result.Classes[i])
                {
                    case DeviationClass.Fail: colors[i] = colorFail; break;
                    case DeviationClass.NearLimit: colors[i] = colorNear; break;
                    default: colors[i] = colorPass; break;
                }
            }

            pointCloudRenderer.UpdateColors(colors);
            sw.Stop();
            LastApplyMs = sw.Elapsed.TotalMilliseconds;
        }

        public void SetTolerance(double value)
        {
            toleranceMm = (float)Math.Max(0.0001, value);
            if (LastResult != null) Reclassify();
        }

        public double ToleranceMm => toleranceMm;
    }
}
