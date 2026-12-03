using System;
using System.Linq;
using NUnit.Framework;
using ScanInspect3D.Core.Geometry;
using ScanInspect3D.Core.Models;
using ScanInspect3D.Core.Sampling;

namespace ScanInspect3D.Tests.EditMode
{
    /// <summary>
    /// STEP 02 — 합성 점군 생성기 검증.
    /// 거리 계산과 공차 판정 테스트(T01~T05)는 STEP 03/04 에서 추가한다.
    /// </summary>
    public sealed class ScanPointGeneratorTests
    {
        private const double Tolerance = 1e-9;

        private static ScanPointGenerator CreateGenerator(int seed = 20261206)
            => new ScanPointGenerator(CylinderSurface.CreateDefault(),
                                      new ScanGenerationOptions { Seed = seed });

        // ── 재현성 ─────────────────────────────────────────────────────────

        [Test]
        public void SameSeed_ProducesIdenticalPoints()
        {
            // 재현성은 순차/병렬 비교와 회귀 테스트의 전제다.
            var a = CreateGenerator().Generate(500);
            var b = CreateGenerator().Generate(500);

            Assert.That(b.Length, Is.EqualTo(a.Length));

            for (int i = 0; i < a.Length; i++)
            {
                // 근사 비교가 아니라 비트 단위로 같아야 한다.
                Assert.That(BitConverter.DoubleToInt64Bits(b[i].Position.X),
                    Is.EqualTo(BitConverter.DoubleToInt64Bits(a[i].Position.X)), $"X at {i}");
                Assert.That(BitConverter.DoubleToInt64Bits(b[i].Position.Y),
                    Is.EqualTo(BitConverter.DoubleToInt64Bits(a[i].Position.Y)), $"Y at {i}");
                Assert.That(BitConverter.DoubleToInt64Bits(b[i].Position.Z),
                    Is.EqualTo(BitConverter.DoubleToInt64Bits(a[i].Position.Z)), $"Z at {i}");
                Assert.That(b[i].Region, Is.EqualTo(a[i].Region), $"Region at {i}");
            }
        }

        [Test]
        public void DifferentSeed_ProducesDifferentPoints()
        {
            var a = CreateGenerator(1).Generate(200);
            var b = CreateGenerator(2).Generate(200);

            bool anyDifferent = a.Zip(b, (x, y) => !x.Position.Equals(y.Position)).Any(d => d);
            Assert.That(anyDifferent, Is.True, "서로 다른 Seed 인데 점군이 동일합니다.");
        }

        // ── 구간 보장 ──────────────────────────────────────────────────────

        [Test]
        public void Generate_ProducesAllThreeRegions()
        {
            // 세 색상이 화면에 실제로 보여야 하므로 구간별 표본을 보장한다.
            var points = CreateGenerator().Generate(1000);

            foreach (ScanRegion region in Enum.GetValues(typeof(ScanRegion)))
            {
                Assert.That(points.Count(p => p.Region == region), Is.GreaterThan(0),
                    $"{region} 구간의 점이 하나도 생성되지 않았습니다.");
            }
        }

        [Test]
        public void Generate_WithThreePoints_StillCoversAllRegions()
        {
            var points = CreateGenerator().Generate(3);

            Assert.That(points.Length, Is.EqualTo(3));
            Assert.That(points.Select(p => p.Region).Distinct().Count(), Is.EqualTo(3),
                "점이 3개일 때 각 구간에 최소 1개씩 배분되어야 합니다.");
        }

        // ── 기대 편차 범위 ─────────────────────────────────────────────────

        [TestCase(ScanRegion.Nominal, 0.0, 1.0)]
        [TestCase(ScanRegion.NearTolerance, 4.2, 4.8)]
        [TestCase(ScanRegion.OutOfTolerance, 11.0, 13.0)]
        public void RadialOffset_StaysWithinDesignedRange(ScanRegion region, double min, double max)
        {
            // 계획서 v1.1 06절의 설계값: 0±1 / 4.5±0.3 / 12±1 mm
            var points = CreateGenerator().Generate(5000).Where(p => p.Region == region).ToArray();
            Assert.That(points, Is.Not.Empty);

            foreach (var p in points)
            {
                double deviation = Math.Abs(p.RadialOffset);
                Assert.That(deviation, Is.InRange(min, max),
                    $"{region} 의 편차 {deviation:F4}mm 가 설계 범위를 벗어났습니다.");
            }
        }

        [Test]
        public void GeneratedPoint_LiesAtExpectedRadius()
        {
            // 점을 r = R + offset 에 놓았으므로, 축 범위 안에서는
            // 설계 표면까지의 거리가 정확히 |offset| 이 된다.
            // STEP 03 의 거리 계산을 이 성질로 검증하게 된다.
            var surface = CylinderSurface.CreateDefault();
            var points = CreateGenerator().Generate(1000);

            foreach (var p in points)
            {
                double radial = Math.Sqrt(p.Position.X * p.Position.X +
                                          p.Position.Z * p.Position.Z);
                Assert.That(radial, Is.EqualTo(surface.Radius + p.RadialOffset).Within(1e-9));
            }
        }

        [Test]
        public void GeneratedPoints_StayWithinAxialRange()
        {
            var surface = CylinderSurface.CreateDefault();
            var points = CreateGenerator().Generate(2000);

            foreach (var p in points)
            {
                Assert.That(p.Position.Y, Is.InRange(0.0, surface.Length));
            }
        }

        [Test]
        public void AllGeneratedPoints_AreFinite()
        {
            // NaN/Infinity 는 공차 판정을 조용히 통과하고 비트 비교를 깨뜨린다.
            var points = CreateGenerator().Generate(2000);
            Assert.That(points.All(p => p.Position.IsFinite), Is.True);
        }

        // ── 입력 검증 ──────────────────────────────────────────────────────

        [TestCase(0)]
        [TestCase(-1)]
        public void Generate_WithNonPositiveCount_Throws(int count)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => CreateGenerator().Generate(count));
        }

        [TestCase(0.0)]
        [TestCase(-5.0)]
        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        public void CylinderSurface_WithInvalidRadius_Throws(double radius)
        {
            Assert.Throws(Is.InstanceOf<ArgumentException>(),
                () => new CylinderSurface(radius, 2000.0));
        }

        [Test]
        public void Generator_WithImpossibleRatios_Throws()
        {
            var options = new ScanGenerationOptions { NearRatio = 0.6, OutRatio = 0.5 };
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new ScanPointGenerator(CylinderSurface.CreateDefault(), options));
        }
    }
}
