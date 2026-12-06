using System.Collections;
using System.Reflection;
using NUnit.Framework;
using ScanInspect3D.Core.Analysis;
using ScanInspect3D.Runtime.Controllers;
using ScanInspect3D.Runtime.Rendering;
using ScanInspect3D.Runtime.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ScanInspect3D.Tests.PlayMode
{
    /// <summary>
    /// InspectionScene 을 실제 Play 모드에서 올려 통합 동작을 검증한다.
    ///
    /// <b>EditMode 테스트가 증명할 수 없는 것만 다룬다</b>
    /// - 씬 참조가 Inspector 에서 실제로 연결되어 있는지
    /// - <c>await Task.Run</c> 이 Unity 메인 스레드로 복귀하는지
    /// - 판정 결과가 Mesh 의 정점 색상에 반영되는지 (<c>mesh.colors32</c> 를 되읽어 확인)
    /// - 점군 재생성 시 이전 결과가 무효화되는지
    ///
    /// <b>이것도 증명할 수 없는 것</b>
    /// 배치모드는 <c>-nographics</c> 로 돌아 Metal 디바이스가 없다. 따라서
    /// "점이 화면에 실제로 보이는가", "HUD 가 제대로 그려지는가" 는 여전히 사람이 봐야 한다.
    /// 여기서 확인하는 것은 <b>GPU 로 올라갈 데이터가 올바른가</b> 까지다.
    /// </summary>
    public sealed class InspectionSceneIntegrationTests
    {
        private const string SceneName = "InspectionScene";
        private const float TimeoutSeconds = 120f;

        private ScanSceneController _scene;
        private AnalysisController _analysis;
        private PointCloudRenderer _renderer;

        [UnitySetUp]
        public IEnumerator LoadScene()
        {
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
            yield return null; // Awake/Start 가 한 프레임 돌게 한다

            _scene = Object.FindAnyObjectByType<ScanSceneController>();
            _analysis = Object.FindAnyObjectByType<AnalysisController>();
            _renderer = Object.FindAnyObjectByType<PointCloudRenderer>();
        }

        // ── 씬 배선 ────────────────────────────────────────────────────────
        // Inspector 연결이 풀리면 기능이 조용히 죽는다. 그걸 테스트로 못박는다.

        [Test]
        public void Scene_HasRequiredComponents()
        {
            Assert.That(_scene, Is.Not.Null, "ScanSceneController 가 씬에 없다.");
            Assert.That(_analysis, Is.Not.Null, "AnalysisController 가 씬에 없다.");
            Assert.That(_renderer, Is.Not.Null, "PointCloudRenderer 가 씬에 없다.");
            // HUD 는 그려지는 모습을 검증하지 않지만, 씬에 붙어 있고 참조가 연결되어
            // 있는지는 확인할 수 있다. 연결이 풀리면 HUD 가 조용히 사라진다.
            var hud = Object.FindAnyObjectByType<AnalysisHud>();
            Assert.That(hud, Is.Not.Null, "AnalysisHud 가 씬에 없다.");
            AssertFieldAssigned(hud, "analysis");
            AssertFieldAssigned(hud, "scanScene");
        }

        [Test]
        public void SerializedReferences_AreAllWired()
        {
            // private [SerializeField] 를 리플렉션으로 직접 들여다본다.
            // Inspector 에서 None 인 칸이 하나라도 있으면 여기서 걸린다.
            AssertFieldAssigned(_analysis, "scanScene");
            AssertFieldAssigned(_analysis, "pointCloudRenderer");
            AssertFieldAssigned(_scene, "pointCloudRenderer");
            AssertFieldAssigned(_scene, "designCylinder");
            AssertFieldAssigned(_scene, "orbitCamera");
        }

        [Test]
        public void Scene_StartsWithGeneratedPoints()
        {
            Assert.That(_scene.Points, Is.Not.Null);
            Assert.That(_scene.Points.Length, Is.EqualTo(1000),
                "씬에 저장된 기본 점 개수는 1,000 이다.");
            Assert.That(_renderer.PointCount, Is.EqualTo(1000),
                "Mesh 에 올라간 정점 수가 생성된 점 수와 다르다.");
        }

        [Test]
        public void Scene_StartsWithNoAnalysisResult()
        {
            Assert.That(_analysis.LastResult, Is.Null);
            Assert.That(_analysis.IsRunning, Is.False);
        }

        // ── 분석 실행 ──────────────────────────────────────────────────────

        [UnityTest]
        public IEnumerator Sequential_ProducesExpectedStatistics()
        {
            yield return RunAnalysis(AnalysisMode.Sequential);

            AnalysisResult r = _analysis.LastResult;
            Assert.That(_analysis.LastError, Is.Null.Or.Empty, "에러가 기록됐다: " + _analysis.LastError);
            Assert.That(r, Is.Not.Null);

            // 시드 고정이므로 아래 값은 결정적이다 (Core 를 단독 실행해 산출한 기대값).
            Assert.That(r.Count, Is.EqualTo(1000));
            Assert.That(r.MeanDeviation, Is.EqualTo(2.812).Within(0.0005));
            Assert.That(r.MaxDeviation, Is.EqualTo(12.973).Within(0.0005));
            Assert.That(r.PassCount, Is.EqualTo(700));
            Assert.That(r.NearLimitCount, Is.EqualTo(150));
            Assert.That(r.FailCount, Is.EqualTo(150));
            Assert.That(r.Mode, Is.EqualTo(AnalysisMode.Sequential));
        }

        [UnityTest]
        public IEnumerator SequentialAndParallel_AgreeInPlayMode()
        {
            // EditMode 에서 비트 단위 동등성을 이미 증명했다.
            // 여기서는 Unity 통합 경로(스냅샷 복사, worker 디스패치)에서도
            // 같은 결과가 나오는지 확인한다.
            yield return RunAnalysis(AnalysisMode.Sequential);
            AnalysisResult seq = _analysis.LastResult;

            double seqMean = seq.MeanDeviation, seqMax = seq.MaxDeviation;
            int seqPass = seq.PassCount, seqNear = seq.NearLimitCount, seqFail = seq.FailCount;

            yield return RunAnalysis(AnalysisMode.Parallel);
            AnalysisResult par = _analysis.LastResult;

            Assert.That(par.Mode, Is.EqualTo(AnalysisMode.Parallel));
            Assert.That(System.BitConverter.DoubleToInt64Bits(par.MeanDeviation),
                Is.EqualTo(System.BitConverter.DoubleToInt64Bits(seqMean)), "평균 비트 불일치");
            Assert.That(System.BitConverter.DoubleToInt64Bits(par.MaxDeviation),
                Is.EqualTo(System.BitConverter.DoubleToInt64Bits(seqMax)), "최대 비트 불일치");
            Assert.That(par.PassCount, Is.EqualTo(seqPass));
            Assert.That(par.NearLimitCount, Is.EqualTo(seqNear));
            Assert.That(par.FailCount, Is.EqualTo(seqFail));
        }

        [UnityTest]
        public IEnumerator Analysis_DoesNotThrowOnMainThread()
        {
            // await 가 메인 스레드로 복귀하지 못하면 AnalysisController 가
            // LastError 에 그 사실을 적고 Unity API 호출을 중단한다.
            yield return RunAnalysis(AnalysisMode.Parallel);
            Assert.That(_analysis.LastError, Is.Null.Or.Empty,
                "메인 스레드 복귀 검사가 실패했다: " + _analysis.LastError);
            Assert.That(_analysis.LastResult, Is.Not.Null,
                "결과가 반영되지 않았다 — 복귀 실패 시 ApplyColors 를 건너뛴다.");
        }

        // ── 색상 반영 — GPU 로 올라갈 데이터를 되읽어 검증 ──────────────────

        [UnityTest]
        public IEnumerator Analysis_WritesClassificationColorsToMesh()
        {
            yield return RunAnalysis(AnalysisMode.Sequential);

            Mesh mesh = GetMesh();
            Color32[] colors = mesh.colors32;
            AnalysisResult r = _analysis.LastResult;

            Assert.That(colors, Is.Not.Null.And.Not.Empty, "Mesh 에 색상이 없다.");
            Assert.That(colors.Length, Is.EqualTo(r.Count),
                "색상 배열 길이가 점 수와 다르다.");
            Assert.That(mesh.vertexCount, Is.EqualTo(r.Count),
                "정점 수가 점 수와 다르다.");

            // 판정별로 색이 몇 개씩 쓰였는지 세어 결과와 대조한다.
            // 색상 배열과 판정 배열의 인덱스 대응이 깨졌으면 여기서 걸린다.
            var seen = new System.Collections.Generic.Dictionary<Color32, int>();
            for (int i = 0; i < colors.Length; i++)
            {
                seen.TryGetValue(colors[i], out int n);
                seen[colors[i]] = n + 1;
            }

            Assert.That(seen.Count, Is.EqualTo(3),
                "판정은 3종류인데 실제로 쓰인 색은 " + seen.Count + "종류다.");

            var counts = new System.Collections.Generic.List<int>(seen.Values);
            counts.Sort();
            Assert.That(counts, Is.EqualTo(new[] { 150, 150, 700 }),
                "색상별 개수가 판정 개수(700/150/150)와 다르다.");
        }

        [UnityTest]
        public IEnumerator ColorIndices_MatchClassificationPerPoint()
        {
            // 개수만 맞고 순서가 섞였을 가능성을 배제한다.
            // 같은 판정을 받은 점들은 반드시 같은 색이어야 한다.
            yield return RunAnalysis(AnalysisMode.Sequential);

            Color32[] colors = GetMesh().colors32;
            AnalysisResult r = _analysis.LastResult;

            var byClass = new System.Collections.Generic.Dictionary<DeviationClass, Color32>();
            for (int i = 0; i < r.Count; i++)
            {
                DeviationClass c = r.Classes[i];
                if (!byClass.TryGetValue(c, out Color32 expected))
                {
                    byClass[c] = colors[i];
                    continue;
                }
                Assert.That(colors[i], Is.EqualTo(expected),
                    $"인덱스 {i}: 판정 {c} 인데 색이 다르다 — 인덱스 대응이 깨졌다.");
            }

            Assert.That(byClass.Count, Is.EqualTo(3));
            // 세 판정의 색이 서로 달라야 구분이 된다.
            Assert.That(byClass[DeviationClass.Pass], Is.Not.EqualTo(byClass[DeviationClass.Fail]));
            Assert.That(byClass[DeviationClass.Pass], Is.Not.EqualTo(byClass[DeviationClass.NearLimit]));
            Assert.That(byClass[DeviationClass.NearLimit], Is.Not.EqualTo(byClass[DeviationClass.Fail]));
        }

        [UnityTest]
        public IEnumerator Analysis_DoesNotMoveVertices()
        {
            // 재채색이 좌표를 건드리지 않는다는 것이 Vertex Color 를 쓰는 이유다.
            Mesh mesh = GetMesh();
            Vector3[] before = mesh.vertices;

            yield return RunAnalysis(AnalysisMode.Sequential);

            Vector3[] after = GetMesh().vertices;
            Assert.That(after.Length, Is.EqualTo(before.Length));
            for (int i = 0; i < before.Length; i++)
                Assert.That(after[i], Is.EqualTo(before[i]), $"인덱스 {i} 좌표가 바뀌었다.");
        }

        // ── 재생성 시 결과 무효화 ──────────────────────────────────────────

        [UnityTest]
        public IEnumerator Regenerate_InvalidatesPreviousResult()
        {
            yield return RunAnalysis(AnalysisMode.Sequential);
            Assert.That(_analysis.LastResult, Is.Not.Null);

            _scene.SetPointCount(10000);
            yield return null;

            Assert.That(_scene.Points.Length, Is.EqualTo(10000));
            Assert.That(_analysis.LastResult, Is.Null,
                "점군이 바뀌었는데 이전 결과가 남아 있다 — HUD 가 옛 통계를 보여준다.");
        }

        [UnityTest]
        public IEnumerator Analysis_WorksAt100kPoints()
        {
            _scene.SetPointCount(100000);
            yield return null;
            Assert.That(_renderer.PointCount, Is.EqualTo(100000));

            yield return RunAnalysis(AnalysisMode.Sequential);
            double mean = _analysis.LastResult.MeanDeviation;
            int fail = _analysis.LastResult.FailCount;

            Assert.That(_analysis.LastResult.Count, Is.EqualTo(100000));
            Assert.That(mean, Is.EqualTo(2.825).Within(0.0005));
            Assert.That(fail, Is.EqualTo(15000));

            yield return RunAnalysis(AnalysisMode.Parallel);
            Assert.That(System.BitConverter.DoubleToInt64Bits(_analysis.LastResult.MeanDeviation),
                Is.EqualTo(System.BitConverter.DoubleToInt64Bits(mean)),
                "10만 점에서 순차/병렬 평균이 다르다.");
            Assert.That(_analysis.LastResult.FailCount, Is.EqualTo(fail));
            Assert.That(GetMesh().colors32.Length, Is.EqualTo(100000));
        }

        [UnityTest]
        public IEnumerator DuplicateRun_IsIgnoredWithoutError()
        {
            _scene.SetPointCount(100000);
            yield return null;

            _analysis.Run(AnalysisMode.Sequential);
            _analysis.Run(AnalysisMode.Sequential);   // 즉시 두 번째 호출

            yield return WaitForCompletion();

            Assert.That(_analysis.LastError, Is.Null.Or.Empty);
            Assert.That(_analysis.LastResult, Is.Not.Null);
            Assert.That(_analysis.LastResult.Count, Is.EqualTo(100000));
        }

        // ── 공차 변경 ──────────────────────────────────────────────────────

        [UnityTest]
        public IEnumerator SetTolerance_ReclassifiesWithoutRecomputing()
        {
            yield return RunAnalysis(AnalysisMode.Sequential);
            double[] distancesBefore = _analysis.LastResult.Distances;
            int failBefore = _analysis.LastResult.FailCount;

            _analysis.SetTolerance(1.0);
            yield return null;

            Assert.That(_analysis.LastResult.Distances, Is.SameAs(distancesBefore),
                "공차만 바꿨는데 거리를 재계산했다.");
            Assert.That(_analysis.LastResult.FailCount, Is.GreaterThan(failBefore),
                "공차를 1mm 로 조이면 불합격이 늘어야 한다.");
            Assert.That(GetMesh().colors32.Length, Is.EqualTo(_analysis.LastResult.Count));
        }

        // ── 헬퍼 ───────────────────────────────────────────────────────────

        private IEnumerator RunAnalysis(AnalysisMode mode)
        {
            _analysis.Run(mode);
            yield return WaitForCompletion();
        }

        private IEnumerator WaitForCompletion()
        {
            float deadline = Time.realtimeSinceStartup + TimeoutSeconds;
            while (_analysis.IsRunning)
            {
                if (Time.realtimeSinceStartup > deadline)
                    Assert.Fail($"분석이 {TimeoutSeconds}초 안에 끝나지 않았다.");
                yield return null;
            }
            yield return null;   // ApplyColors 가 끝난 프레임 다음까지
        }

        private Mesh GetMesh()
        {
            var filter = _renderer.GetComponent<MeshFilter>();
            Assert.That(filter, Is.Not.Null, "MeshFilter 가 없다.");
            Mesh mesh = filter.sharedMesh;
            Assert.That(mesh, Is.Not.Null, "Mesh 가 생성되지 않았다.");
            return mesh;
        }

        private static void AssertFieldAssigned(MonoBehaviour target, string fieldName)
        {
            FieldInfo f = target.GetType().GetField(fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.That(f, Is.Not.Null,
                $"{target.GetType().Name}.{fieldName} 필드가 없다 (이름이 바뀌었나?).");
            object value = f.GetValue(target);
            Assert.That(value as Object, Is.Not.Null,
                $"{target.GetType().Name}.{fieldName} 가 Inspector 에서 연결되지 않았다 (None).");
        }
    }
}
