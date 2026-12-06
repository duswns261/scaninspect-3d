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
        // Inspector 직렬화는 float 로 한다. Unity 문서는 Min/Range 속성을 int·float
        // 기준으로 설명하므로, double 필드에 붙였을 때의 동작은 보장되지 않는다.
        // (실제로 그려지는지는 확인하지 않았다 — 보장된 쪽을 쓴다.)
        // Core 로 넘길 때 한 번만 double 로 올린다 (단일 변환 경계).
        [Header("공차")]
        [SerializeField, Min(0.0001f)] private float toleranceMm = 5.0f;
        [SerializeField, Range(0.1f, 1f)] private float warnFactor = 0.8f;

        [Header("씬 참조")]
        [SerializeField] private ScanSceneController scanScene;
        [SerializeField] private PointCloudRenderer pointCloudRenderer;

        // 정합(Registration): 스캔 점군이 설계와 같은 좌표계에 놓이도록 맞추는 단계.
        // 현장에서는 이것이 선행되지 않으면 편차 계산 자체가 의미를 잃는다.
        // 기본값은 꺼짐이다. 정합 추정은 이미 정렬된 점군에서도 작은 보정값을 내놓아
        // 기준 수치를 흔든다. 시연에서 "정합 전 → 후"를 보여주려면 전(前) 상태가
        // 기준이어야 한다.
        [Header("정합 — A 키로 적용/해제")]
        [SerializeField] private bool useRegistration = false;

        // 판정 색상(합격/경고/불합격)과 부호 색상(안쪽/바깥쪽)을 전환한다.
        // 합격 여부와 "어느 방향으로 틀어졌는가"는 다른 정보다.
        [Header("색상 모드 — V 키로 전환")]
        [SerializeField] private DeviationColorMode colorMode = DeviationColorMode.Classification;

        // 부호 색상의 포화 기준 (mm). 0 이하로 두면 공차 값을 그대로 쓴다.
        // 공차를 기준으로 삼아야 ±T 에서 색이 완전히 포화되고, 그 안쪽 편차가
        // 흰색으로 뭉개지지 않는다. 15mm 처럼 크게 잡았더니 대부분의 점이
        // 구분되지 않는 흰색으로 나왔다 (실측 확인).
        [SerializeField] private float signedColorScaleMm = 0f;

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

        /// <summary>마지막 정합 추정 결과. 정합을 끄거나 아직 안 돌렸으면 null.</summary>
        public AlignmentEstimate LastAlignment { get; private set; }

        /// <summary>정합을 적용하는가.</summary>
        public bool UseRegistration => useRegistration;

        /// <summary>정합 추정에 걸린 시간 (ms).</summary>
        public double LastAlignMs { get; private set; }

        /// <summary>현재 색상 모드.</summary>
        public DeviationColorMode ColorMode => colorMode;

        public void SetColorMode(DeviationColorMode mode)
        {
            if (colorMode == mode) return;
            colorMode = mode;
            if (LastResult != null) ApplyColors(LastResult);
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.A)) SetRegistrationEnabled(!useRegistration);

            if (Input.GetKeyDown(KeyCode.V))
            {
                SetColorMode(colorMode == DeviationColorMode.Classification
                    ? DeviationColorMode.SignedDeviation
                    : DeviationColorMode.Classification);
            }
        }

        public void SetRegistrationEnabled(bool enabled)
        {
            if (useRegistration == enabled) return;
            useRegistration = enabled;
            LastResult = null;       // 전제가 바뀌었으므로 이전 결과는 무효다
            LastAlignment = null;
        }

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
            if (scanScene != null)
            {
                scanScene.PointsRegenerated += InvalidateResult;
                scanScene.DisplayModeChanged += OnDisplayModeChanged;
            }
        }

        private void OnDestroyInternal()
        {
            if (scanScene != null)
            {
                scanScene.PointsRegenerated -= InvalidateResult;
                scanScene.DisplayModeChanged -= OnDisplayModeChanged;
            }
        }

        // 표시 모드가 바뀌면 같은 결과를 다른 색으로 다시 칠한다.
        // 거리를 다시 계산하지 않는다 — 바뀐 것은 표현뿐이다.
        private void OnDisplayModeChanged(SceneDisplayMode mode)
        {
            if (LastResult != null) ApplyColors(LastResult);
        }

        private void InvalidateResult()
        {
            LastResult = null;
            LastAlignment = null;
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
                bool registration = useRegistration;

                // ── Worker 스레드: 정합 추정 + 순수 계산 ───────────────────
                // 정합도 Core 연산이라 worker 에서 돈다. Unity API 를 쓰지 않는다.
                var sw = Stopwatch.StartNew();
                AlignmentEstimate alignment = null;
                double alignMs = 0.0;

                AnalysisResult result = await Task.Run(() =>
                {
                    Point3D[] input = snapshot;

                    if (registration)
                    {
                        var alignWatch = Stopwatch.StartNew();
                        alignment = new AlignmentEstimator(surface).Estimate(snapshot);

                        // 추정한 보정을 적용한 복사본을 만든다. 원본은 건드리지 않는다.
                        var aligned = new Point3D[snapshot.Length];
                        for (int i = 0; i < snapshot.Length; i++)
                            aligned[i] = alignment.Correction.Apply(snapshot[i]);

                        alignWatch.Stop();
                        alignMs = alignWatch.Elapsed.TotalMilliseconds;
                        input = aligned;
                    }

                    return analyzer.Analyze(input, tolerance, mode);
                });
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
                LastAlignMs = alignMs;
                LastAlignment = alignment;
                LastResult = result;

                ApplyColors(result);

                Debug.Log($"[Analysis] {result} | 정합={(registration ? (alignment?.ToString() ?? "실패") : "미적용")} " +
                          $"| compute={LastComputeMs:F2}ms (정합 {LastAlignMs:F2}ms) " +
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

            // 실측 모드는 판정을 보여주지 않는 화면이다. 결과가 이미 있어도
            // 색으로 새어 나가면 "스캐너 원본"이라는 주장이 거짓이 된다.
            if (scanScene != null && scanScene.DisplayMode == SceneDisplayMode.Scan)
            {
                Color32 raw = scanScene.RawScanColor;
                for (int i = 0; i < colors.Length; i++) colors[i] = raw;
            }
            else if (colorMode == DeviationColorMode.SignedDeviation)
            {
                // 발산형(diverging) 색상: 안쪽 ← 파랑 · 0 ≈ 흰색 · 바깥쪽 → 빨강.
                // 계측에서 "재료가 모자란가 남는가"를 한눈에 보기 위한 표현이다.
                float scale = signedColorScaleMm > 0f
                    ? signedColorScaleMm
                    : Mathf.Max(0.1f, (float)CurrentTolerance.Value);
                for (int i = 0; i < colors.Length; i++)
                {
                    float t = Mathf.Clamp((float)(result.SignedDistances[i] / scale), -1f, 1f);
                    colors[i] = SignedColor(t);
                }
            }
            else
            {
                for (int i = 0; i < colors.Length; i++)
                {
                    switch (result.Classes[i])
                    {
                        case DeviationClass.Fail: colors[i] = colorFail; break;
                        case DeviationClass.NearLimit: colors[i] = colorNear; break;
                        default: colors[i] = colorPass; break;
                    }
                }
            }

            pointCloudRenderer.UpdateColors(colors);
            sw.Stop();
            LastApplyMs = sw.Elapsed.TotalMilliseconds;
        }

        /// <summary>t ∈ [-1, 1] 을 파랑–흰색–빨강으로 보간한다.</summary>
        private static Color32 SignedColor(float t)
        {
            if (t >= 0f)
            {
                // 흰색 → 빨강
                byte g = (byte)Mathf.RoundToInt(Mathf.Lerp(245f, 40f, t));
                return new Color32(235, g, g, 255);
            }

            // 흰색 → 파랑
            byte r = (byte)Mathf.RoundToInt(Mathf.Lerp(245f, 40f, -t));
            return new Color32(r, r, 235, 255);
        }

        public void SetTolerance(double value)
        {
            toleranceMm = (float)Math.Max(0.0001, value);
            if (LastResult != null) Reclassify();
        }

        public double ToleranceMm => toleranceMm;
    }
}
