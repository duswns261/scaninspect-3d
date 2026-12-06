using System;

namespace ScanInspect3D.Core.Analysis
{
    /// <summary>편차 판정 결과.</summary>
    public enum DeviationClass
    {
        /// <summary>정상. d &lt; 0.8T</summary>
        Pass = 0,

        /// <summary>경계 근접. 0.8T ≤ d ≤ T. <b>합격이다.</b> 시각적 경고일 뿐이다.</summary>
        NearLimit = 1,

        /// <summary>공차 초과. d &gt; T. 불합격.</summary>
        Fail = 2,
    }

    /// <summary>
    /// 공차 규격과 판정 규칙.
    ///
    /// <b>경계 포함 관계를 명확히 정의한다.</b>
    /// <code>
    ///   d &lt; 0.8T        → Pass      (녹색)
    ///   0.8T ≤ d ≤ T    → NearLimit (주황) ← 합격
    ///   d &gt; T           → Fail      (빨강)
    /// </code>
    ///
    /// <b>정확히 d = T 인 점은 합격이다.</b> &gt; 와 &gt;= 를 혼동하면 경계값 테스트가 깨진다.
    ///
    /// 주황(NearLimit)은 "곧 공차를 벗어날 수 있는 영역"을 눈으로 보여주는 장치이며
    /// <b>합격 기준을 바꾸지 않는다.</b>
    /// 품질 관리에서 관리한계(control limit)와 규격한계(spec limit)를 나누는 것과 같은 개념이다.
    /// </summary>
    public sealed class ToleranceSpec
    {
        /// <summary>공차 T (mm). 양수여야 한다.</summary>
        public double Value { get; }

        /// <summary>경고 구간의 시작 비율. 기본 0.8 → 0.8T 부터 주황.</summary>
        public double WarnFactor { get; }

        /// <summary>경고 구간 하한 (mm) = Value × WarnFactor.</summary>
        public double WarnThreshold => Value * WarnFactor;

        public ToleranceSpec(double value, double warnFactor = 0.8)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
                throw new ArgumentException("공차가 유한한 값이 아닙니다.", nameof(value));
            if (value <= 0.0)
                throw new ArgumentOutOfRangeException(nameof(value), value, "공차는 0보다 커야 합니다.");
            if (double.IsNaN(warnFactor) || warnFactor <= 0.0 || warnFactor > 1.0)
                throw new ArgumentOutOfRangeException(nameof(warnFactor), warnFactor,
                    "경고 비율은 0 초과 1 이하여야 합니다.");

            Value = value;
            WarnFactor = warnFactor;
        }

        /// <summary>이 프로젝트의 기본 공차: 5mm, 경고 구간 4mm 부터.</summary>
        public static ToleranceSpec CreateDefault() => new ToleranceSpec(5.0);

        /// <summary>거리(mm)를 판정한다. 분기 순서가 경계 포함 관계를 결정한다.</summary>
        public DeviationClass Classify(double deviation)
        {
            if (deviation > Value) return DeviationClass.Fail;        // d > T
            if (deviation >= WarnThreshold) return DeviationClass.NearLimit; // 0.8T ≤ d ≤ T
            return DeviationClass.Pass;                                // d < 0.8T
        }

        public override string ToString() =>
            $"T={Value}mm (경고 {WarnThreshold}mm 이상)";
    }
}
