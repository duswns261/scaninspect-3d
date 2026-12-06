using System;

namespace ScanInspect3D.Core.Benchmark
{
    /// <summary>한 점 개수에 대한 측정 결과. 생성 후 변경되지 않는다.</summary>
    public sealed class BenchmarkCase
    {
        public int PointCount { get; }

        /// <summary>점군 생성 시간 (ms). 분석 시간과 분리해서 본다.</summary>
        public double GenerationMs { get; }

        /// <summary>순차 모드 반복 측정값 (ms). 워밍업은 제외돼 있다.</summary>
        public double[] SequentialSamples { get; }

        /// <summary>병렬 모드 반복 측정값 (ms).</summary>
        public double[] ParallelSamples { get; }

        public double SequentialMedianMs { get; }
        public double ParallelMedianMs { get; }

        /// <summary>
        /// 순차 중앙값 / 병렬 중앙값. 1보다 작으면 <b>병렬이 더 느린 것</b>이며
        /// 그 경우도 그대로 기록한다. 분모가 0이면 null (비율 미산정).
        /// </summary>
        public double? Speedup { get; }

        /// <summary>
        /// 모든 반복에서 두 모드의 거리·통계·분류가 비트 단위로 일치했는가.
        /// 성능 수치는 결과가 같을 때만 의미가 있다.
        /// </summary>
        public bool OutputsIdentical { get; }

        /// <summary>일치하지 않았다면 그 내용. 일치했으면 null.</summary>
        public string MismatchDetail { get; }

        /// <summary>
        /// 집계(분류·합·최대) 구간만의 시간 (ms, 중앙값). 두 모드가 공유하는 순차 구간이다.
        /// <see cref="DeviationAnalyzer.Reclassify"/> 가 거리 재계산 없이 집계만 하므로
        /// 그 시간을 재면 집계 비용을 분리할 수 있다.
        /// </summary>
        public double AggregationMedianMs { get; }

        /// <summary>전체에서 집계를 뺀 거리 계산 구간 (ms). 병렬화 대상은 이 부분뿐이다.</summary>
        public double SequentialDistanceMs => Math.Max(0.0, SequentialMedianMs - AggregationMedianMs);
        public double ParallelDistanceMs => Math.Max(0.0, ParallelMedianMs - AggregationMedianMs);

        /// <summary>거리 계산 구간만의 속도 비. 분모가 0이면 null.</summary>
        public double? DistanceSpeedup => ParallelDistanceMs > 0.0
            ? SequentialDistanceMs / ParallelDistanceMs
            : (double?)null;

        /// <summary>전체 시간에서 집계가 차지하는 비율 (순차 기준, 0~1).</summary>
        public double AggregationShare => SequentialMedianMs > 0.0
            ? AggregationMedianMs / SequentialMedianMs
            : 0.0;

        public double MeanDeviationMm { get; }
        public double MaxDeviationMm { get; }
        public int FailCount { get; }

        public BenchmarkCase(int pointCount, double generationMs,
                             double[] sequentialSamples, double[] parallelSamples,
                             double[] aggregationSamples,
                             bool outputsIdentical, string mismatchDetail,
                             double meanDeviationMm, double maxDeviationMm, int failCount)
        {
            PointCount = pointCount;
            GenerationMs = generationMs;
            SequentialSamples = sequentialSamples ?? throw new ArgumentNullException(nameof(sequentialSamples));
            ParallelSamples = parallelSamples ?? throw new ArgumentNullException(nameof(parallelSamples));

            SequentialMedianMs = Median(sequentialSamples);
            ParallelMedianMs = Median(parallelSamples);

            // 0으로 나누지 않는다. 측정 분해능 아래로 떨어지면 비율을 적지 않는다.
            Speedup = ParallelMedianMs > 0.0
                ? SequentialMedianMs / ParallelMedianMs
                : (double?)null;

            AggregationMedianMs = Median(aggregationSamples
                ?? throw new ArgumentNullException(nameof(aggregationSamples)));

            OutputsIdentical = outputsIdentical;
            MismatchDetail = mismatchDetail;
            MeanDeviationMm = meanDeviationMm;
            MaxDeviationMm = maxDeviationMm;
            FailCount = failCount;
        }

        /// <summary>
        /// 중앙값. 평균이 아니라 중앙값을 쓰는 이유는 OS 스케줄링이나 GC 로 인한
        /// 단발성 이상치가 평균을 끌어올리기 때문이다.
        /// </summary>
        public static double Median(double[] samples)
        {
            if (samples == null || samples.Length == 0)
                throw new ArgumentException("표본이 비어 있다.", nameof(samples));

            var sorted = (double[])samples.Clone();
            Array.Sort(sorted);

            int mid = sorted.Length / 2;
            return sorted.Length % 2 == 1
                ? sorted[mid]
                : (sorted[mid - 1] + sorted[mid]) * 0.5;
        }

        public double SequentialMinMs => Min(SequentialSamples);
        public double SequentialMaxMs => Max(SequentialSamples);
        public double ParallelMinMs => Min(ParallelSamples);
        public double ParallelMaxMs => Max(ParallelSamples);

        private static double Min(double[] a) { double m = a[0]; foreach (var v in a) if (v < m) m = v; return m; }
        private static double Max(double[] a) { double m = a[0]; foreach (var v in a) if (v > m) m = v; return m; }
    }
}
