using System;

namespace ScanInspect3D.Core.Analysis
{
    /// <summary>분석 실행 방식.</summary>
    public enum AnalysisMode
    {
        /// <summary>단일 스레드 for 루프.</summary>
        Sequential = 0,

        /// <summary>Parallel.For. 같은 거리 함수를 쓴다.</summary>
        Parallel = 1,
    }

    /// <summary>
    /// 편차 분석 결과. 생성 후 변경되지 않는다.
    ///
    /// 거리 배열을 그대로 들고 있는 이유: 공차를 바꿔 다시 분류할 때
    /// 거리를 재계산하지 않고 재분류만 하면 되기 때문이다.
    /// </summary>
    public sealed class AnalysisResult
    {
        /// <summary>점별 편차 (mm). 입력 배열과 같은 순서·길이.</summary>
        public double[] Distances { get; }

        /// <summary>
        /// 점별 <b>부호 있는</b> 편차 (mm). 크기는 <see cref="Distances"/> 와 같다.
        /// 양수 = 설계면 바깥, 음수 = 안쪽. 판정에는 쓰이지 않고 시각화에만 쓴다.
        /// </summary>
        public double[] SignedDistances { get; }

        /// <summary>점별 판정. Distances 와 같은 순서·길이.</summary>
        public DeviationClass[] Classes { get; }

        public int Count => Distances.Length;

        /// <summary>평균 편차 (mm).</summary>
        public double MeanDeviation { get; }

        /// <summary>최대 편차 (mm).</summary>
        public double MaxDeviation { get; }

        public int PassCount { get; }
        public int NearLimitCount { get; }
        public int FailCount { get; }

        /// <summary>공차 초과 비율 (0~1).</summary>
        public double FailRatio => Count == 0 ? 0.0 : (double)FailCount / Count;

        public ToleranceSpec Tolerance { get; }
        public AnalysisMode Mode { get; }

        internal AnalysisResult(double[] distances, double[] signedDistances,
                                DeviationClass[] classes,
                                double meanDeviation, double maxDeviation,
                                int passCount, int nearLimitCount, int failCount,
                                ToleranceSpec tolerance, AnalysisMode mode)
        {
            Distances = distances ?? throw new ArgumentNullException(nameof(distances));
            SignedDistances = signedDistances ?? throw new ArgumentNullException(nameof(signedDistances));
            Classes = classes ?? throw new ArgumentNullException(nameof(classes));
            MeanDeviation = meanDeviation;
            MaxDeviation = maxDeviation;
            PassCount = passCount;
            NearLimitCount = nearLimitCount;
            FailCount = failCount;
            Tolerance = tolerance;
            Mode = mode;
        }

        public override string ToString() =>
            $"{Mode} | {Count:N0} pts | mean={MeanDeviation:F3}mm max={MaxDeviation:F3}mm | " +
            $"pass={PassCount:N0} near={NearLimitCount:N0} fail={FailCount:N0} ({FailRatio:P2})";
    }
}
