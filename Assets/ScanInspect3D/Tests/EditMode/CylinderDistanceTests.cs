using System;
using NUnit.Framework;
using ScanInspect3D.Core.Geometry;
using ScanInspect3D.Core.Models;

namespace ScanInspect3D.Tests.EditMode
{
    /// <summary>
    /// T01~T03 — 유한 원통 측면까지의 거리.
    /// 기댓값은 손으로 계산 가능한 값만 사용한다 (docs/study/02 §4 의 예제와 동일).
    /// 해석적 기댓값 비교이므로 부동소수점 허용오차를 둔다.
    /// </summary>
    public sealed class CylinderDistanceTests
    {
        private const double Eps = 1e-9;
        private static CylinderSurface Surface => CylinderSurface.CreateDefault(); // R=500, L=2000

        // ── T01: 표면 위의 점 → 0 ──────────────────────────────────────────
        [TestCase(500.0, 1000.0, 0.0)]
        [TestCase(300.0, 1000.0, 400.0)]   // r = √(300²+400²) = 500, 축 비정렬
        [TestCase(-500.0, 0.0, 0.0)]       // 축 범위 하한 포함
        [TestCase(0.0, 2000.0, 500.0)]     // 축 범위 상한 포함
        public void PointOnSurface_HasZeroDeviation(double x, double y, double z)
        {
            Assert.That(Surface.DistanceTo(new Point3D(x, y, z)), Is.EqualTo(0.0).Within(Eps));
        }

        // ── T02: 반경 방향으로만 벗어남 → |dr| ─────────────────────────────
        [TestCase(503.0, 1000.0, 0.0, 3.0)]    // 바깥쪽 3mm
        [TestCase(497.0, 1000.0, 0.0, 3.0)]    // 안쪽 3mm — 부호가 사라진다
        [TestCase(0.0, 1000.0, 505.0, 5.0)]    // z축 방향 5mm
        public void RadialOffsetOnly_EqualsAbsoluteOffset(double x, double y, double z,
                                                          double expected)
        {
            Assert.That(Surface.DistanceTo(new Point3D(x, y, z)), Is.EqualTo(expected).Within(Eps));
        }

        [Test]
        public void InsideAndOutside_SameMagnitude_GiveSameDistance()
        {
            // unsigned distance 임을 명시적으로 고정한다.
            double outside = Surface.DistanceTo(new Point3D(503.0, 1000.0, 0.0));
            double inside = Surface.DistanceTo(new Point3D(497.0, 1000.0, 0.0));
            Assert.That(inside, Is.EqualTo(outside).Within(Eps));
        }

        // ── T03: 반경 + 축 방향 동시 → 피타고라스 ──────────────────────────
        [TestCase(503.0, 2004.0, 0.0, 5.0)]     // dr=3, dy=4 → 5  (3-4-5)
        [TestCase(503.0, -4.0, 0.0, 5.0)]       // 아래쪽 끝단도 동일
        [TestCase(505.0, -12.0, 0.0, 13.0)]     // dr=5, dy=12 → 13 (5-12-13)
        public void RadialAndAxialOffset_CombineByPythagoras(double x, double y, double z,
                                                             double expected)
        {
            // 단순 덧셈(3+4=7)이 아니라 √(3²+4²)=5 임을 확인한다.
            Assert.That(Surface.DistanceTo(new Point3D(x, y, z)), Is.EqualTo(expected).Within(Eps));
        }

        // ── cap 제외의 결과 ────────────────────────────────────────────────
        [Test]
        public void PointAboveEndCap_MeasuresToRim_NotToCap()
        {
            // (0, 2100, 0): 축 위, 끝단에서 100mm 위.
            // 측면 기준 → √(500² + 100²) ≈ 509.902mm
            // cap 이 있었다면 → 100mm. 정의가 다른 값이다.
            double d = Surface.DistanceTo(new Point3D(0.0, 2100.0, 0.0));
            Assert.That(d, Is.EqualTo(Math.Sqrt(500.0 * 500.0 + 100.0 * 100.0)).Within(Eps));
            Assert.That(d, Is.Not.EqualTo(100.0).Within(1.0),
                "cap 까지의 거리(100mm)가 나오면 측면 정의가 깨진 것이다.");
        }

        [Test]
        public void PointOnAxis_IsRadiusAway()
        {
            Assert.That(Surface.DistanceTo(new Point3D(0.0, 1000.0, 0.0)),
                Is.EqualTo(500.0).Within(Eps));
        }

        [Test]
        public void Distance_IsNeverNegative()
        {
            var rnd = new ScanInspect3D.Core.Sampling.DeterministicRandom(7);
            for (int i = 0; i < 2000; i++)
            {
                var p = new Point3D(rnd.NextDouble(-2000, 2000),
                                    rnd.NextDouble(-2000, 4000),
                                    rnd.NextDouble(-2000, 2000));
                Assert.That(Surface.DistanceTo(p), Is.GreaterThanOrEqualTo(0.0));
            }
        }

        // ── 입력 검증 ──────────────────────────────────────────────────────
        [TestCase(0.0, 2000.0)]
        [TestCase(-1.0, 2000.0)]
        [TestCase(500.0, 0.0)]
        [TestCase(500.0, -1.0)]
        [TestCase(double.NaN, 2000.0)]
        [TestCase(500.0, double.PositiveInfinity)]
        public void InvalidDimensions_Throw(double radius, double length)
        {
            Assert.Throws(Is.InstanceOf<ArgumentException>(),
                () => new CylinderSurface(radius, length));
        }
    }
}
