using System.Collections;
using System.Diagnostics;
using NUnit.Framework;
using ScanInspect3D.Core.Analysis;
using ScanInspect3D.Core.Geometry;
using ScanInspect3D.Core.Models;
using ScanInspect3D.Runtime.Controllers;
using ScanInspect3D.Runtime.Rendering;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Debug = UnityEngine.Debug;

namespace ScanInspect3D.Tests.PlayMode
{
    /// <summary>
    /// Core 분석 바깥의 비용을 잰다 — 계획서 8.2 가 "별도 측정"하라고 한 항목이다.
    ///
    /// <b>재는 것</b>
    /// 1. <c>Task.Run</c> 디스패치 + <c>await</c> 복귀 왕복 비용
    /// 2. 판정 → <c>Color32[]</c> 변환 + <c>mesh.colors32</c> 업로드 비용
    ///
    /// Core 벤치마크(Editor, <c>-executeMethod</c>)는 순수 계산만 잰다.
    /// 사용자가 버튼을 눌렀을 때 체감하는 시간은 이 둘을 더한 값이다.
    ///
    /// <b>이 테스트는 수치를 단정하지 않는다.</b> 값이 비정상적으로 크지 않은지만
    /// 확인하고, 실제 수치는 로그로 남겨 기록 문서에 옮긴다. 1회성 측정이라
    /// 성능표의 중앙값과 같은 지위로 쓰지 않는다.
    /// </summary>
    public sealed class RuntimeOverheadTests
    {
        private const int PointCount = 100000;
        private const int Repeats = 5;

        [UnityTest]
        public IEnumerator Measure_DispatchAndMeshUploadOverhead()
        {
            yield return SceneManager.LoadSceneAsync("InspectionScene", LoadSceneMode.Single);
            yield return null;

            var scene = Object.FindAnyObjectByType<ScanSceneController>();
            var analysis = Object.FindAnyObjectByType<AnalysisController>();
            var cloud = Object.FindAnyObjectByType<PointCloudRenderer>();
            Assert.That(scene, Is.Not.Null);
            Assert.That(analysis, Is.Not.Null);
            Assert.That(cloud, Is.Not.Null);

            scene.SetPointCount(PointCount);
            yield return null;

            // ── 비교 기준: 같은 입력에 대한 Core 단독 시간 ──────────────────
            var snapshot = new Point3D[scene.Points.Length];
            for (int i = 0; i < snapshot.Length; i++) snapshot[i] = scene.Points[i].Position;

            var analyzer = new DeviationAnalyzer(
                new CylinderSurface(scene.RadiusMm, scene.LengthMm));
            var tolerance = analysis.CurrentTolerance;

            analyzer.Analyze(snapshot, tolerance, AnalysisMode.Parallel);   // 워밍업
            analysis.Run(AnalysisMode.Parallel);                            // 워밍업
            while (analysis.IsRunning) yield return null;
            yield return null;

            var coreOnly = new double[Repeats];
            for (int i = 0; i < Repeats; i++)
            {
                var sw = Stopwatch.StartNew();
                analyzer.Analyze(snapshot, tolerance, AnalysisMode.Parallel);
                sw.Stop();
                coreOnly[i] = sw.Elapsed.TotalMilliseconds;
                yield return null;
            }

            // ── 컨트롤러 경유 (디스패치 포함) ───────────────────────────────
            var viaController = new double[Repeats];
            var applyMs = new double[Repeats];
            for (int i = 0; i < Repeats; i++)
            {
                analysis.Run(AnalysisMode.Parallel);
                while (analysis.IsRunning) yield return null;
                yield return null;

                viaController[i] = analysis.LastComputeMs;
                applyMs[i] = analysis.LastApplyMs;
            }

            double coreMedian = Core.Benchmark.BenchmarkCase.Median(coreOnly);
            double ctrlMedian = Core.Benchmark.BenchmarkCase.Median(viaController);
            double applyMedian = Core.Benchmark.BenchmarkCase.Median(applyMs);
            double dispatch = ctrlMedian - coreMedian;

            Debug.Log($"[Overhead] {PointCount:N0}점 ×{Repeats}회 중앙값 | " +
                      $"Core 단독 {coreMedian:F3}ms | 컨트롤러 경유 {ctrlMedian:F3}ms | " +
                      $"디스패치 차이 {dispatch:F3}ms | 색상 변환+업로드 {applyMedian:F3}ms");

            Assert.That(analysis.LastError, Is.Null.Or.Empty);
            Assert.That(coreMedian, Is.GreaterThan(0.0), "Core 시간이 0이면 측정이 안 된 것이다.");
            Assert.That(ctrlMedian, Is.GreaterThan(0.0));
            Assert.That(applyMedian, Is.GreaterThan(0.0));

            // 디스패치 왕복이 계산 자체보다 10배 이상 크면 구조가 잘못된 것이다.
            Assert.That(dispatch, Is.LessThan(coreMedian * 10.0 + 50.0),
                $"디스패치 오버헤드가 비정상적으로 크다: {dispatch:F3}ms");
        }
    }
}
