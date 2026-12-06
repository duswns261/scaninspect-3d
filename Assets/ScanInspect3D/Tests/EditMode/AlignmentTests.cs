using System;
using System.Linq;
using NUnit.Framework;
using ScanInspect3D.Core.Analysis;
using ScanInspect3D.Core.Geometry;
using ScanInspect3D.Core.Models;
using ScanInspect3D.Core.Sampling;

namespace ScanInspect3D.Tests.EditMode
{
    /// <summary>
    /// 설치 오차(강체 변환)와 정합 추정.
    ///
    /// 시공 정합성 검증에서 가장 흔한 문제는 배관이 찌그러진 것이 아니라
    /// <b>제 위치에 설치되지 않은 것</b>이다. 이 테스트는 두 가지를 고정한다.
    /// 1. 정합을 하지 않으면 멀쩡한 배관도 대량 불합격으로 나온다
    /// 2. 횡방향 밀림은 둘레 방향 코사인 패턴으로 나타나므로 최소제곱으로 복원된다
    /// </summary>
    public sealed class AlignmentTests
    {
        private static CylinderSurface Surface => CylinderSurface.CreateDefault(); // R=500 L=2000

        private static Point3D[] Generate(int count, RigidTransform transform)
        {
            var generator = new ScanPointGenerator(CylinderSurface.CreateDefault(),
                                                   new ScanGenerationOptions());
            return generator.Generate(count)
                            .Select(p => transform.Apply(p.Position))
                            .ToArray();
        }

        // ── 부호 있는 편차 ────────────────────────────────────────────────

        [TestCase(503.0, 1000.0, 0.0, 3.0)]
        [TestCase(497.0, 1000.0, 0.0, -3.0)]
        [TestCase(505.0, 1000.0, 0.0, 5.0)]
        [TestCase(500.0, 1000.0, 0.0, 0.0)]
        public void SignedDistance_CarriesRadialDirection(double x, double y, double z,
                                                          double expected)
        {
            Assert.That(Surface.SignedDistanceTo(new Point3D(x, y, z)),
                Is.EqualTo(expected).Within(1e-9));
        }

        [Test]
        public void SignedDistance_MagnitudeIsBitIdenticalToUnsigned()
        {
            // |signed| 가 DistanceTo 와 비트 단위로 같아야 기존 기대값이 유지된다.
            var random = new DeterministicRandom(99);
            var surface = Surface;

            for (int i = 0; i < 2000; i++)
            {
                var p = new Point3D(random.NextDouble(-1500, 1500),
                                    random.NextDouble(-500, 2500),
                                    random.NextDouble(-1500, 1500));

                Assert.That(BitConverter.DoubleToInt64Bits(Math.Abs(surface.SignedDistanceTo(p))),
                    Is.EqualTo(BitConverter.DoubleToInt64Bits(surface.DistanceTo(p))),
                    $"인덱스 {i}: |signed| 와 distance 의 비트가 다르다.");
            }
        }

        [Test]
        public void SignedDistances_AreExposedInResult()
        {
            var points = Generate(1000, RigidTransform.Identity);
            var result = new DeviationAnalyzer(Surface)
                .Analyze(points, ToleranceSpec.CreateDefault(), AnalysisMode.Sequential);

            Assert.That(result.SignedDistances, Is.Not.Null);
            Assert.That(result.SignedDistances.Length, Is.EqualTo(result.Count));

            for (int i = 0; i < result.Count; i++)
                Assert.That(Math.Abs(result.SignedDistances[i]),
                    Is.EqualTo(result.Distances[i]).Within(0.0));

            // 생성기는 안쪽·바깥쪽 양방향 잡음을 주므로 두 부호가 모두 나와야 한다.
            Assert.That(result.SignedDistances.Any(d => d > 0), Is.True, "바깥쪽 점이 없다.");
            Assert.That(result.SignedDistances.Any(d => d < 0), Is.True, "안쪽 점이 없다.");
        }

        // ── 강체 변환 ─────────────────────────────────────────────────────

        [Test]
        public void Translation_MovesPointByExactAmount()
        {
            var t = RigidTransform.FromTranslation(8.0, 3.0, -5.0);
            Point3D moved = t.Apply(new Point3D(500.0, 1000.0, 0.0));

            Assert.That(moved.X, Is.EqualTo(508.0).Within(1e-12));
            Assert.That(moved.Y, Is.EqualTo(1003.0).Within(1e-12));
            Assert.That(moved.Z, Is.EqualTo(-5.0).Within(1e-12));
        }

        [Test]
        public void Identity_ChangesNothing()
        {
            var p = new Point3D(123.0, 456.0, -789.0);
            Point3D q = RigidTransform.Identity.Apply(p);
            Assert.That(q.X, Is.EqualTo(p.X));
            Assert.That(q.Y, Is.EqualTo(p.Y));
            Assert.That(q.Z, Is.EqualTo(p.Z));
            Assert.That(RigidTransform.Identity.IsIdentity, Is.True);
        }

        [Test]
        public void ApplyInverse_RoundTripsWithTranslation()
        {
            var t = RigidTransform.FromTranslation(12.0, -4.0, 7.0);
            var p = new Point3D(480.0, 250.0, 130.0);
            Point3D back = t.ApplyInverse(t.Apply(p));

            Assert.That(back.X, Is.EqualTo(p.X).Within(1e-9));
            Assert.That(back.Y, Is.EqualTo(p.Y).Within(1e-9));
            Assert.That(back.Z, Is.EqualTo(p.Z).Within(1e-9));
        }

        [Test]
        public void ApplyInverse_RoundTripsWithTilt()
        {
            // 회전이 섞여도 왕복이 성립해야 한다. 적용 순서를 뒤집어 되돌리기 때문이다.
            var t = new RigidTransform(4.0, 1.0, 2.0, 0.6, -0.35, 1000.0);
            var p = new Point3D(480.0, 250.0, 130.0);
            Point3D back = t.ApplyInverse(t.Apply(p));

            Assert.That(back.X, Is.EqualTo(p.X).Within(1e-9));
            Assert.That(back.Y, Is.EqualTo(p.Y).Within(1e-9));
            Assert.That(back.Z, Is.EqualTo(p.Z).Within(1e-9));
        }

        [Test]
        public void Inverse_IsRejectedWhenTiltPresent()
        {
            // 회전 + 평행이동의 역은 같은 구조체로 표현되지 않는다. 조용히 틀린 값을
            // 돌려주는 대신 예외를 던진다.
            var t = new RigidTransform(1.0, 0.0, 0.0, 0.5, 0.0, 1000.0);
            Assert.Throws<NotSupportedException>(() => t.Inverse());
        }

        [TestCase(double.NaN, 0.0, 0.0, 0.0, 0.0)]
        [TestCase(0.0, double.PositiveInfinity, 0.0, 0.0, 0.0)]
        [TestCase(0.0, 0.0, 0.0, double.NaN, 0.0)]
        public void InvalidTransform_Throws(double tx, double ty, double tz,
                                            double tiltX, double tiltZ)
        {
            Assert.Throws<ArgumentException>(
                () => new RigidTransform(tx, ty, tz, tiltX, tiltZ, 0.0));
        }

        // ── 정합을 하지 않으면 어떻게 되는가 ★ ─────────────────────────────

        [Test]
        public void WithoutRegistration_MisalignedPipeFailsMassively()
        {
            // 배관 자체는 멀쩡하다. 9mm 밀려 설치됐을 뿐이다.
            var tolerance = ToleranceSpec.CreateDefault();          // T = 5mm
            var analyzer = new DeviationAnalyzer(Surface);

            AnalysisResult aligned = analyzer.Analyze(
                Generate(10000, RigidTransform.Identity), tolerance, AnalysisMode.Sequential);

            AnalysisResult misaligned = analyzer.Analyze(
                Generate(10000, RigidTransform.FromTranslation(9.0, 0.0, 0.0)),
                tolerance, AnalysisMode.Sequential);

            Assert.That(aligned.FailCount, Is.EqualTo(1500),
                "정합된 상태에서는 생성기가 심은 결함 15%만 불합격이어야 한다.");
            Assert.That(misaligned.FailCount, Is.GreaterThan(aligned.FailCount * 3),
                "9mm 밀림만으로 불합격이 폭증해야 한다 — 정합이 선행되어야 하는 이유.");
        }

        // ── 정합 추정 ★ ───────────────────────────────────────────────────

        [TestCase(9.0, 0.0)]
        [TestCase(0.0, 7.0)]
        [TestCase(-6.0, 4.0)]
        [TestCase(3.0, -3.0)]
        public void Estimator_RecoversLateralTranslation(double offsetX, double offsetZ)
        {
            var points = Generate(20000, RigidTransform.FromTranslation(offsetX, 0.0, offsetZ));
            AlignmentEstimate estimate = new AlignmentEstimator(Surface).Estimate(points);

            // 결함 구간이 추정을 약간 끌어당기므로 정확한 일치는 요구하지 않는다.
            Assert.That(estimate.EstimatedOffsetX, Is.EqualTo(offsetX).Within(1.0));
            Assert.That(estimate.EstimatedOffsetZ, Is.EqualTo(offsetZ).Within(1.0));
        }

        [Test]
        public void Registration_RestoresOriginalFailCount()
        {
            // 정합 → 분석 순서로 처리하면 원래 결함만 남아야 한다.
            var misalignment = RigidTransform.FromTranslation(9.0, 0.0, 0.0);
            var points = Generate(10000, misalignment);

            AlignmentEstimate estimate = new AlignmentEstimator(Surface).Estimate(points);
            Point3D[] corrected = points.Select(p => estimate.Correction.Apply(p)).ToArray();

            AnalysisResult result = new DeviationAnalyzer(Surface)
                .Analyze(corrected, ToleranceSpec.CreateDefault(), AnalysisMode.Sequential);

            // 생성기가 심은 결함은 1,500개. 정합이 완벽하지 않으므로 여유를 둔다.
            Assert.That(result.FailCount, Is.EqualTo(1500).Within(400),
                $"정합 후 불합격이 원래 결함 수준으로 돌아와야 한다 (실제 {result.FailCount}).");
        }

        [Test]
        public void Estimator_IgnoresAxialTranslation()
        {
            // 축 방향으로 밀어도 측면 모양은 그대로다 — 원리적으로 추정 불가능하다.
            // 이걸 모르고 "정합했으니 됐다"고 하면 틀린다. 그래서 테스트로 박아둔다.
            var points = Generate(5000, RigidTransform.FromTranslation(0.0, 50.0, 0.0));
            AlignmentEstimate estimate = new AlignmentEstimator(Surface).Estimate(points);

            Assert.That(estimate.EstimatedOffsetMagnitude, Is.LessThan(1.0),
                "축 방향 이동이 횡방향 밀림으로 잘못 추정됐다.");
        }

        [Test]
        public void Estimator_OnAlignedCloud_ReportsNearZero()
        {
            var points = Generate(10000, RigidTransform.Identity);
            AlignmentEstimate estimate = new AlignmentEstimator(Surface).Estimate(points);

            Assert.That(estimate.EstimatedOffsetMagnitude, Is.LessThan(1.5),
                "이미 정합된 점군에서 큰 밀림이 추정됐다.");
        }

        [Test]
        public void Trimming_ReducesBiasFromDefects()
        {
            // 결함이 한쪽에 몰려 있으면 단순 최소제곱이 끌려간다.
            // 잔차가 큰 점을 버리고 다시 맞추면 참값에 가까워져야 한다.
            const double trueOffset = 9.0;
            var points = Generate(20000, RigidTransform.FromTranslation(trueOffset, 0.0, 0.0));

            double plain = new AlignmentEstimator(Surface) { TrimIterations = 0 }
                .Estimate(points).EstimatedOffsetMagnitude;
            double trimmed = new AlignmentEstimator(Surface) { TrimIterations = 2 }
                .Estimate(points).EstimatedOffsetMagnitude;

            Assert.That(Math.Abs(trimmed - trueOffset),
                Is.LessThanOrEqualTo(Math.Abs(plain - trueOffset)),
                $"트리밍이 추정을 악화시켰다 (단순 {plain:F3}, 트리밍 {trimmed:F3}, 참값 {trueOffset}).");
        }

        [Test]
        public void Estimator_ReportsInlierCount()
        {
            var points = Generate(10000, RigidTransform.FromTranslation(9.0, 0.0, 0.0));
            AlignmentEstimate estimate = new AlignmentEstimator(Surface).Estimate(points);

            Assert.That(estimate.TotalCount, Is.EqualTo(10000));
            Assert.That(estimate.InlierCount, Is.LessThan(estimate.TotalCount),
                "트리밍이 켜져 있으면 inlier 가 전체보다 적어야 한다.");
            Assert.That(estimate.InlierCount, Is.GreaterThan(1000));
        }

        // ── 입력 검증 ──────────────────────────────────────────────────────

        [Test]
        public void Estimator_WithNullPoints_Throws()
        {
            Assert.Throws<ArgumentNullException>(
                () => new AlignmentEstimator(Surface).Estimate(null));
        }

        [Test]
        public void Estimator_WithTooFewPoints_Throws()
        {
            // 미지수가 2개라 점 3개는 있어야 한다.
            Assert.Throws<ArgumentException>(
                () => new AlignmentEstimator(Surface).Estimate(new Point3D[2]));
        }

        [Test]
        public void Estimator_WithNonFinitePoint_Throws()
        {
            var points = new[]
            {
                new Point3D(500, 1000, 0),
                new Point3D(0, 1000, 500),
                new Point3D(double.NaN, 0, 0),
            };
            Assert.Throws<ArgumentException>(
                () => new AlignmentEstimator(Surface).Estimate(points));
        }

        [Test]
        public void Estimator_WithNullSurface_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new AlignmentEstimator(null));
        }

        [TestCase(-1)]
        public void Estimator_WithNegativeTrimIterations_Throws(int iterations)
        {
            var estimator = new AlignmentEstimator(Surface) { TrimIterations = iterations };
            Assert.Throws<InvalidOperationException>(() => estimator.Estimate(Generate(100, RigidTransform.Identity)));
        }

        [TestCase(-0.1)]
        [TestCase(0.95)]
        public void Estimator_WithInvalidTrimRatio_Throws(double ratio)
        {
            var estimator = new AlignmentEstimator(Surface) { TrimRatio = ratio };
            Assert.Throws<InvalidOperationException>(() => estimator.Estimate(Generate(100, RigidTransform.Identity)));
        }
    }
}
