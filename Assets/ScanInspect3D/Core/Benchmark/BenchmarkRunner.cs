using System;
using System.Collections.Generic;
using System.Diagnostics;
using ScanInspect3D.Core.Analysis;
using ScanInspect3D.Core.Geometry;
using ScanInspect3D.Core.Models;
using ScanInspect3D.Core.Sampling;

namespace ScanInspect3D.Core.Benchmark
{
    /// <summary>
    /// 순차/병렬 분석의 소요 시간을 측정한다.
    ///
    /// <b>측정 규칙</b> (계획서 8.2)
    /// 1. 두 모드는 <b>같은 배열</b>을 입력으로 받는다. 점군을 다시 생성하지 않는다.
    /// 2. 각 모드를 <b>워밍업</b>한 뒤 측정한다. JIT 컴파일과 스레드 풀 기동 비용을
    ///    첫 회에 몰아넣어 측정값에서 빼기 위해서다.
    /// 3. 5회 이상 반복하고 <b>중앙값</b>을 쓴다. 평균은 단발성 이상치에 끌려간다.
    /// 4. <see cref="Stopwatch"/> 는 <see cref="DeviationAnalyzer.Analyze"/> 구간만 감싼다.
    ///    점군 생성은 따로 재고, Task.Run 스케줄링과 Mesh 갱신은 Core 밖이라 여기서 안 잰다.
    /// 5. <b>결과가 같은지 매 반복 확인한다.</b> 다른 답을 더 빨리 내는 것은 개선이 아니다.
    ///
    /// 병렬이 더 느리게 나와도 그대로 기록한다. 작은 입력에서는 스레드 분배 비용이
    /// 계산량을 넘어서므로 실제로 느려진다.
    /// </summary>
    public sealed class BenchmarkRunner
    {
        /// <summary>측정 전 버리는 실행 횟수.</summary>
        public int WarmupIterations { get; set; } = 2;

        /// <summary>측정에 쓰는 반복 횟수. 홀수로 두면 중앙값이 실제 표본값이 된다.</summary>
        public int MeasuredIterations { get; set; } = 7;

        private readonly CylinderSurface _surface;
        private readonly ToleranceSpec _tolerance;
        private readonly int _seed;

        public BenchmarkRunner(CylinderSurface surface, ToleranceSpec tolerance, int seed)
        {
            _surface = surface ?? throw new ArgumentNullException(nameof(surface));
            _tolerance = tolerance ?? throw new ArgumentNullException(nameof(tolerance));
            _seed = seed;
        }

        public static BenchmarkRunner CreateDefault() =>
            new BenchmarkRunner(CylinderSurface.CreateDefault(), ToleranceSpec.CreateDefault(), 20261206);

        public IReadOnlyList<BenchmarkCase> Run(IReadOnlyList<int> pointCounts,
                                                Action<string> log = null)
        {
            if (pointCounts == null) throw new ArgumentNullException(nameof(pointCounts));
            if (WarmupIterations < 1)
                throw new InvalidOperationException("워밍업 없이 측정하면 JIT 비용이 섞인다.");
            if (MeasuredIterations < 5)
                throw new InvalidOperationException("반복 5회 미만은 중앙값의 의미가 없다.");

            var results = new List<BenchmarkCase>(pointCounts.Count);
            foreach (int count in pointCounts)
            {
                log?.Invoke($"[Benchmark] {count:N0} 점 측정 시작");
                results.Add(RunOne(count, log));
            }
            return results;
        }

        private BenchmarkCase RunOne(int pointCount, Action<string> log)
        {
            var analyzer = new DeviationAnalyzer(_surface);

            // ── 점군 생성 (분석 시간과 분리) ───────────────────────────────
            var generator = new ScanPointGenerator(_surface, new ScanGenerationOptions { Seed = _seed });

            var genWatch = Stopwatch.StartNew();
            ScanPoint[] scan = generator.Generate(pointCount);
            var points = new Point3D[scan.Length];
            for (int i = 0; i < scan.Length; i++) points[i] = scan[i].Position;
            genWatch.Stop();

            // ── 워밍업 ────────────────────────────────────────────────────
            // 결과는 버린다. JIT, 스레드 풀 기동, 캐시 적재 비용을 여기서 소모시킨다.
            for (int i = 0; i < WarmupIterations; i++)
            {
                analyzer.Analyze(points, _tolerance, AnalysisMode.Sequential);
                analyzer.Analyze(points, _tolerance, AnalysisMode.Parallel);
            }

            // ── 측정 ──────────────────────────────────────────────────────
            var seqSamples = new double[MeasuredIterations];
            var parSamples = new double[MeasuredIterations];

            // 집계 구간만 따로 잰다. Reclassify 는 거리를 재계산하지 않고
            // Aggregate 만 호출하므로, 그 시간이 곧 집계 비용이다.
            // 이 구간은 두 모드가 공유하는 순차 코드라서 병렬화의 상한을 결정한다 (암달의 법칙).
            var aggSamples = new double[MeasuredIterations];

            AnalysisResult reference = null;
            string mismatch = null;

            for (int i = 0; i < MeasuredIterations; i++)
            {
                var sw = Stopwatch.StartNew();
                AnalysisResult seq = analyzer.Analyze(points, _tolerance, AnalysisMode.Sequential);
                sw.Stop();
                seqSamples[i] = sw.Elapsed.TotalMilliseconds;

                sw.Restart();
                AnalysisResult par = analyzer.Analyze(points, _tolerance, AnalysisMode.Parallel);
                sw.Stop();
                parSamples[i] = sw.Elapsed.TotalMilliseconds;

                sw.Restart();
                analyzer.Reclassify(seq, _tolerance);
                sw.Stop();
                aggSamples[i] = sw.Elapsed.TotalMilliseconds;

                // 매 반복마다 두 모드가 같은 답을 냈는지 본다.
                reference ??= seq;
                mismatch ??= Compare(seq, par, i, "순차 vs 병렬");
                mismatch ??= Compare(reference, seq, i, "반복 간 순차");
            }

            log?.Invoke($"[Benchmark] {pointCount:N0} 점 | " +
                        $"생성 {genWatch.Elapsed.TotalMilliseconds:F3}ms | " +
                        $"순차 중앙값 {BenchmarkCase.Median(seqSamples):F4}ms | " +
                        $"병렬 중앙값 {BenchmarkCase.Median(parSamples):F4}ms | " +
                        $"집계 {BenchmarkCase.Median(aggSamples):F4}ms | " +
                        $"일치 {(mismatch == null ? "예" : "아니오: " + mismatch)}");

            return new BenchmarkCase(pointCount, genWatch.Elapsed.TotalMilliseconds,
                                     seqSamples, parSamples, aggSamples,
                                     mismatch == null, mismatch,
                                     reference.MeanDeviation, reference.MaxDeviation,
                                     reference.FailCount);
        }

        /// <summary>비트 단위 비교. 허용오차를 두지 않는다.</summary>
        private static string Compare(AnalysisResult a, AnalysisResult b, int iteration, string label)
        {
            if (a.Count != b.Count)
                return $"{label} (반복 {iteration}): 길이 {a.Count} vs {b.Count}";

            for (int i = 0; i < a.Count; i++)
            {
                if (BitConverter.DoubleToInt64Bits(a.Distances[i]) !=
                    BitConverter.DoubleToInt64Bits(b.Distances[i]))
                    return $"{label} (반복 {iteration}): 인덱스 {i} 거리 비트 불일치 " +
                           $"({a.Distances[i]:R} vs {b.Distances[i]:R})";

                if (a.Classes[i] != b.Classes[i])
                    return $"{label} (반복 {iteration}): 인덱스 {i} 분류 불일치";
            }

            if (BitConverter.DoubleToInt64Bits(a.MeanDeviation) !=
                BitConverter.DoubleToInt64Bits(b.MeanDeviation))
                return $"{label} (반복 {iteration}): 평균 비트 불일치";

            if (BitConverter.DoubleToInt64Bits(a.MaxDeviation) !=
                BitConverter.DoubleToInt64Bits(b.MaxDeviation))
                return $"{label} (반복 {iteration}): 최대 비트 불일치";

            if (a.PassCount != b.PassCount || a.NearLimitCount != b.NearLimitCount
                || a.FailCount != b.FailCount)
                return $"{label} (반복 {iteration}): 분류 개수 불일치";

            return null;
        }
    }
}
