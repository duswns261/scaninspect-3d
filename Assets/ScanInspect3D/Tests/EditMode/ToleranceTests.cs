using System;
using NUnit.Framework;
using ScanInspect3D.Core.Analysis;

namespace ScanInspect3D.Tests.EditMode
{
    /// <summary>T04 — 공차 경계값 판정. 경계를 양쪽에서 찌른다.</summary>
    public sealed class ToleranceTests
    {
        private static ToleranceSpec T5 => ToleranceSpec.CreateDefault(); // T=5, warn=4

        [TestCase(0.0, DeviationClass.Pass)]
        [TestCase(3.99, DeviationClass.Pass)]
        [TestCase(3.9999999, DeviationClass.Pass)]
        [TestCase(4.0, DeviationClass.NearLimit)]   // 0.8T — 경고 시작, 합격
        [TestCase(4.99, DeviationClass.NearLimit)]
        [TestCase(5.0, DeviationClass.NearLimit)]   // 정확히 T — 합격
        [TestCase(5.0000001, DeviationClass.Fail)]
        [TestCase(5.01, DeviationClass.Fail)]
        [TestCase(100.0, DeviationClass.Fail)]
        public void Classify_RespectsBoundaries(double deviation, DeviationClass expected)
        {
            Assert.That(T5.Classify(deviation), Is.EqualTo(expected));
        }

        [Test]
        public void DeviationEqualToTolerance_Passes()
        {
            // 계획서 명시 사항: "정확히 T 인 점은 PASS".
            // > 와 >= 를 혼동하면 여기가 깨진다.
            Assert.That(T5.Classify(5.0), Is.Not.EqualTo(DeviationClass.Fail));
        }

        [Test]
        public void NearLimit_IsVisualOnly_NotAFailure()
        {
            // 주황은 합격 기준을 바꾸지 않는다.
            foreach (double d in new[] { 4.0, 4.5, 5.0 })
                Assert.That(T5.Classify(d), Is.EqualTo(DeviationClass.NearLimit));
        }

        [Test]
        public void WarnThreshold_IsEightyPercent()
        {
            Assert.That(T5.WarnThreshold, Is.EqualTo(4.0).Within(1e-12));
        }

        [TestCase(0.0)]
        [TestCase(-1.0)]
        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        public void InvalidTolerance_Throws(double value)
        {
            Assert.Throws(Is.InstanceOf<ArgumentException>(), () => new ToleranceSpec(value));
        }

        [TestCase(0.0)]
        [TestCase(-0.5)]
        [TestCase(1.5)]
        public void InvalidWarnFactor_Throws(double factor)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new ToleranceSpec(5.0, factor));
        }
    }
}
