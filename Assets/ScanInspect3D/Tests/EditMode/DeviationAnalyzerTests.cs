using System;
using System.Linq;
using NUnit.Framework;
using ScanInspect3D.Core.Analysis;
using ScanInspect3D.Core.Geometry;
using ScanInspect3D.Core.Models;
using ScanInspect3D.Core.Sampling;

namespace ScanInspect3D.Tests.EditMode
{
    /// <summary>T05·T07 — 통계 집계와 순차/병렬 동등성.</summary>
    public sealed class DeviationAnalyzerTests
    {
        private static DeviationAnalyzer NewAnalyzer() =>
            new DeviationAnalyzer(CylinderSurface.CreateDefault());   // R=500, L=2000

        private static Point3D[] HandMadeSet()
        {
            // 거리를 손으로 계산할 수 있는 5점. T=5 기준 판정이 결정적이다.
            return new[]
            {
                new Point3D(500.0, 1000.0, 0.0),   // d = 0      → Pass
                new Point3D(502.0, 1000.0, 0.0),   // d = 2      → Pass
                new Point3D(504.0, 1000.0, 0.0),   // d = 4      → NearLimit (= 0.8T)
                new Point3D(495.0, 1000.0, 0.0),   // d = 5      → NearLimit (= T)
                new Point3D(503.0, 2004.0, 0.0),   // dr=3, dy=4 → d = 5  → NearLimit
            };
        }

        // ── T05: 통계 ──────────────────────────────────────────────────────
        [Test]
        public void Statistics_MatchHandComputedValues()
        {
            // 거리: 0, 2, 4, 5, 5  → sum 16, mean 3.2, max 5
            // 판정: Pass, Pass, NearLimit, NearLimit, NearLimit
            var result = NewAnalyzer().Analyze(HandMadeSet(), ToleranceSpec.CreateDefault(),
                                               AnalysisMode.Sequential);

            Assert.That(result.Count, Is.EqualTo(5));
            Assert.That(result.Distances, Is.EqualTo(new[] { 0.0, 2.0, 4.0, 5.0, 5.0 }).Within(1e-9));
            Assert.That(result.MeanDeviation, Is.EqualTo(3.2).Within(1e-9));
            Assert.That(result.MaxDeviation, Is.EqualTo(5.0).Within(1e-9));
            Assert.That(result.PassCount, Is.EqualTo(2));
            Assert.That(result.NearLimitCount, Is.EqualTo(3));
            Assert.That(result.FailCount, Is.EqualTo(0));
            Assert.That(result.FailRatio, Is.EqualTo(0.0).Within(1e-12));
        }

        [Test]
        public void Statistics_MatchPlanSpecifiedCase_T05()
        {
            // 계획서 8.1 T05 를 글자 그대로 옮긴 케이스:
            // "편차 [0, 3, 9]mm, T=5 → 평균 4, 최대 9, 초과 1"
            var points = new[]
            {
                new Point3D(500.0, 1000.0, 0.0),   // d = 0
                new Point3D(503.0, 1000.0, 0.0),   // d = 3
                new Point3D(509.0, 1000.0, 0.0),   // d = 9
            };

            var result = NewAnalyzer().Analyze(points, ToleranceSpec.CreateDefault(),
                                               AnalysisMode.Sequential);

            Assert.That(result.MeanDeviation, Is.EqualTo(4.0).Within(1e-9));
            Assert.That(result.MaxDeviation, Is.EqualTo(9.0).Within(1e-9));
            Assert.That(result.FailCount, Is.EqualTo(1));
            Assert.That(result.Classes[0], Is.EqualTo(DeviationClass.Pass));
            Assert.That(result.Classes[1], Is.EqualTo(DeviationClass.Pass));
            Assert.That(result.Classes[2], Is.EqualTo(DeviationClass.Fail));
        }

        [Test]
        public void ClassCounts_AlwaysSumToPointCount()
        {
            var points = GeneratePoints(5000);
            var result = NewAnalyzer().Analyze(points, ToleranceSpec.CreateDefault(),
                                               AnalysisMode.Sequential);
            Assert.That(result.PassCount + result.NearLimitCount + result.FailCount,
                Is.EqualTo(result.Count));
        }

        [Test]
        public void MaxDeviation_EqualsMaximumOfDistances()
        {
            var result = NewAnalyzer().Analyze(GeneratePoints(5000),
                ToleranceSpec.CreateDefault(), AnalysisMode.Sequential);
            Assert.That(result.MaxDeviation, Is.EqualTo(result.Distances.Max()).Within(0.0));
        }

        [Test]
        public void MeanDeviation_LiesBetweenMinAndMax()
        {
            var result = NewAnalyzer().Analyze(GeneratePoints(5000),
                ToleranceSpec.CreateDefault(), AnalysisMode.Sequential);
            Assert.That(result.MeanDeviation, Is.GreaterThanOrEqualTo(result.Distances.Min()));
            Assert.That(result.MeanDeviation, Is.LessThanOrEqualTo(result.MaxDeviation));
        }

        [Test]
        public void FailRatio_MatchesFailCountOverTotal()
        {
            // 공차를 매우 작게 잡아 Fail 이 실제로 생기도록 만든다.
            var result = NewAnalyzer().Analyze(GeneratePoints(2000), new ToleranceSpec(0.5),
                                               AnalysisMode.Sequential);
            Assert.That(result.FailCount, Is.GreaterThan(0),
                "공차 0.5mm 에서는 Fail 이 존재해야 한다 — 없으면 테스트 자체가 무의미하다.");
            Assert.That(result.FailRatio,
                Is.EqualTo((double)result.FailCount / result.Count).Within(1e-12));
        }

        [Test]
        public void GeneratedOutOfToleranceRegion_IsDetectedAsFail()
        {
            // 생성기가 심은 결함을 분석기가 실제로 찾아내는지 — 엔드투엔드 확인.
            var generator = new ScanPointGenerator(CylinderSurface.CreateDefault(), new ScanGenerationOptions());
            ScanPoint[] scan = generator.Generate(20000);
            var result = NewAnalyzer().Analyze(scan.Select(s => s.Position).ToArray(),
                ToleranceSpec.CreateDefault(), AnalysisMode.Sequential);

            for (int i = 0; i < scan.Length; i++)
            {
                if (scan[i].Region != ScanRegion.OutOfTolerance) continue;
                // 설계상 offset 12mm ± noise 1mm → 항상 5mm 초과.
                Assert.That(result.Classes[i], Is.EqualTo(DeviationClass.Fail),
                    $"OutOfTolerance 점 {i} 가 Fail 로 분류되지 않았다 (d={result.Distances[i]}).");
            }
            Assert.That(result.FailCount, Is.GreaterThan(0));
        }

        [Test]
        public void ComputedDistance_MatchesGeneratorRadialOffset()
        {
            // 생성기는 r = R + offset 위치에 점을 놓는다. 측면 범위 안이면
            // 참값 편차는 정확히 |offset| 이다. 독립적인 두 경로가 일치해야 한다.
            var generator = new ScanPointGenerator(CylinderSurface.CreateDefault(), new ScanGenerationOptions());
            ScanPoint[] scan = generator.Generate(3000);
            var analyzer = NewAnalyzer();

            foreach (ScanPoint p in scan)
            {
                double computed = analyzer.Surface.DistanceTo(p.Position);
                Assert.That(computed, Is.EqualTo(Math.Abs(p.RadialOffset)).Within(1e-9));
            }
        }

        // ── T07: 순차/병렬 비트 단위 동등성 ────────────────────────────────
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(999)]
        [TestCase(10000)]
        [TestCase(100000)]
        public void SequentialAndParallel_ProduceBitIdenticalDistances(int count)
        {
            var points = GeneratePoints(count);
            var analyzer = NewAnalyzer();
            var tolerance = ToleranceSpec.CreateDefault();

            AnalysisResult seq = analyzer.Analyze(points, tolerance, AnalysisMode.Sequential);
            AnalysisResult par = analyzer.Analyze(points, tolerance, AnalysisMode.Parallel);

            // 거리 계산은 점마다 독립이고 쓰기 인덱스가 겹치지 않으므로
            // 반올림 오차조차 달라질 이유가 없다. epsilon 없이 비교한다.
            for (int i = 0; i < count; i++)
            {
                Assert.That(BitConverter.DoubleToInt64Bits(par.Distances[i]),
                    Is.EqualTo(BitConverter.DoubleToInt64Bits(seq.Distances[i])),
                    $"인덱스 {i} 에서 비트 패턴이 다르다: seq={seq.Distances[i]:R}, par={par.Distances[i]:R}");
            }
        }

        [Test]
        public void SequentialAndParallel_ProduceIdenticalStatistics()
        {
            // 집계는 병렬 모드에서도 순차로 수행된다 → 합산 순서가 같다 →
            // 평균도 비트 단위로 같아야 한다.
            var points = GeneratePoints(100000);
            var analyzer = NewAnalyzer();
            var tolerance = ToleranceSpec.CreateDefault();

            AnalysisResult seq = analyzer.Analyze(points, tolerance, AnalysisMode.Sequential);
            AnalysisResult par = analyzer.Analyze(points, tolerance, AnalysisMode.Parallel);

            Assert.That(BitConverter.DoubleToInt64Bits(par.MeanDeviation),
                Is.EqualTo(BitConverter.DoubleToInt64Bits(seq.MeanDeviation)));
            Assert.That(BitConverter.DoubleToInt64Bits(par.MaxDeviation),
                Is.EqualTo(BitConverter.DoubleToInt64Bits(seq.MaxDeviation)));
            Assert.That(par.PassCount, Is.EqualTo(seq.PassCount));
            Assert.That(par.NearLimitCount, Is.EqualTo(seq.NearLimitCount));
            Assert.That(par.FailCount, Is.EqualTo(seq.FailCount));
            Assert.That(par.Classes, Is.EqualTo(seq.Classes));
        }

        [Test]
        public void Mode_IsRecordedInResult()
        {
            var points = GeneratePoints(10);
            var analyzer = NewAnalyzer();
            Assert.That(analyzer.Analyze(points, ToleranceSpec.CreateDefault(),
                AnalysisMode.Sequential).Mode, Is.EqualTo(AnalysisMode.Sequential));
            Assert.That(analyzer.Analyze(points, ToleranceSpec.CreateDefault(),
                AnalysisMode.Parallel).Mode, Is.EqualTo(AnalysisMode.Parallel));
        }

        // ── 재분류 ─────────────────────────────────────────────────────────
        [Test]
        public void Reclassify_KeepsDistances_AndChangesOnlyClasses()
        {
            var points = GeneratePoints(5000);
            var analyzer = NewAnalyzer();
            AnalysisResult first = analyzer.Analyze(points, ToleranceSpec.CreateDefault(),
                                                    AnalysisMode.Sequential);
            AnalysisResult relaxed = analyzer.Reclassify(first, new ToleranceSpec(20.0));

            Assert.That(relaxed.Distances, Is.SameAs(first.Distances),
                "재분류는 거리를 재계산하지 않는다 — 같은 배열을 공유해야 한다.");
            Assert.That(relaxed.MeanDeviation,
                Is.EqualTo(first.MeanDeviation).Within(0.0));
            Assert.That(relaxed.FailCount, Is.LessThanOrEqualTo(first.FailCount));
            Assert.That(relaxed.Tolerance.Value, Is.EqualTo(20.0));
        }

        [Test]
        public void Reclassify_WithTighterTolerance_IncreasesFailCount()
        {
            var points = GeneratePoints(5000);
            var analyzer = NewAnalyzer();
            AnalysisResult baseline = analyzer.Analyze(points, ToleranceSpec.CreateDefault(),
                                                       AnalysisMode.Sequential);
            AnalysisResult tight = analyzer.Reclassify(baseline, new ToleranceSpec(1.0));
            Assert.That(tight.FailCount, Is.GreaterThan(baseline.FailCount));
        }

        // ── 입력 검증 ──────────────────────────────────────────────────────
        [Test]
        public void Analyze_WithNullPoints_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => NewAnalyzer()
                .Analyze(null, ToleranceSpec.CreateDefault(), AnalysisMode.Sequential));
        }

        [Test]
        public void Analyze_WithEmptyArray_Throws()
        {
            // 빈 입력은 평균이 정의되지 않는다. 0 을 조용히 반환하지 않고 거부한다.
            Assert.Throws<ArgumentException>(() => NewAnalyzer()
                .Analyze(new Point3D[0], ToleranceSpec.CreateDefault(), AnalysisMode.Sequential));
        }

        [TestCase(double.NaN, 0.0, 0.0)]
        [TestCase(0.0, double.PositiveInfinity, 0.0)]
        [TestCase(0.0, 0.0, double.NegativeInfinity)]
        public void Analyze_WithNonFinitePoint_Throws(double x, double y, double z)
        {
            var points = new[] { new Point3D(500.0, 1000.0, 0.0), new Point3D(x, y, z) };
            Assert.Throws<ArgumentException>(() => NewAnalyzer()
                .Analyze(points, ToleranceSpec.CreateDefault(), AnalysisMode.Sequential));
        }

        [Test]
        public void Analyzer_WithNullSurface_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new DeviationAnalyzer(null));
        }

        // ── 헬퍼 ───────────────────────────────────────────────────────────
        private static Point3D[] GeneratePoints(int count)
        {
            // 분석기 테스트는 생성기의 난수 품질에 의존하지 않도록
            // 고정 시드 생성기 하나만 쓴다.
            return new ScanPointGenerator(CylinderSurface.CreateDefault(), new ScanGenerationOptions()).Generate(count)
                .Select(p => p.Position).ToArray();
        }
    }
}
