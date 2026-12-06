using System;
using System.Threading;
using System.Threading.Tasks;
using ScanInspect3D.Core.Geometry;
using ScanInspect3D.Core.Models;

namespace ScanInspect3D.Core.Analysis
{
    /// <summary>
    /// 점군과 설계 표면 사이의 편차를 계산하고 공차로 판정한다.
    ///
    /// <b>순차/병렬이 같은 결과를 내도록 보장하는 네 가지 규칙</b>
    ///
    /// 1. <b>같은 거리 함수.</b> 두 모드 모두 <see cref="IDesignSurface.DistanceTo"/> 를 호출한다.
    ///    모드별로 다른 코드를 두면 비교가 무의미해진다.
    /// 2. <b>입력은 불변으로 취급.</b> 계산 중 입력 배열을 수정하지 않는다.
    /// 3. <b>출력 인덱스가 서로 겹치지 않는다.</b> 각 반복이 distances[i] 한 칸에만 쓴다.
    ///    공유 카운터에 동시에 쓰지 않으므로 경쟁 조건이 없고 락도 필요 없다.
    /// 4. <b>집계는 계산이 전부 끝난 뒤 순차로.</b> 부동소수점 덧셈은 결합법칙이 성립하지 않아
    ///    (a+b)+c ≠ a+(b+c) 가 될 수 있다. 병렬로 부분합을 만들어 합치면
    ///    실행할 때마다 평균이 미세하게 달라진다. 그래서 집계만큼은 항상 같은 순서로 수행한다.
    ///
    /// 이 네 가지가 지켜지면 <b>같은 프로세스·런타임·CPU에서</b> 두 모드의 결과가
    /// 비트 단위로 일치한다. 다른 런타임이나 다른 CPU까지 보장하지는 않는다.
    ///
    /// Unity API 를 전혀 쓰지 않으므로 worker thread 에서 안전하게 실행된다.
    /// </summary>
    public sealed class DeviationAnalyzer
    {
        private readonly IDesignSurface _surface;

        /// <summary>
        /// 기준 설계면. 테스트가 분석기와 <b>같은</b> 거리 함수로 기댓값을 만들 수 있도록
        /// 노출한다 (분석기가 내부적으로 다른 면을 쓰지 않음을 보장).
        /// </summary>
        public IDesignSurface Surface => _surface;

        public DeviationAnalyzer(IDesignSurface surface)
        {
            _surface = surface ?? throw new ArgumentNullException(nameof(surface));
        }

        /// <summary>
        /// 편차를 계산하고 판정한다.
        /// </summary>
        /// <param name="points">입력 점군 (mm). 비어 있으면 예외.</param>
        /// <param name="tolerance">공차 규격.</param>
        /// <param name="mode">순차 또는 병렬.</param>
        /// <param name="cancellationToken">
        /// 병렬 모드에서만 관찰된다. 취소는 Core 수준에서만 지원하며,
        /// Runtime 이 끝까지 처리하지 않는 한 "취소 기능이 있다"고 표시하지 않는다.
        /// </param>
        public AnalysisResult Analyze(Point3D[] points,
                                      ToleranceSpec tolerance,
                                      AnalysisMode mode,
                                      CancellationToken cancellationToken = default)
        {
            ValidateInput(points, tolerance);

            var distances = new double[points.Length];

            // 부호 있는 편차를 함께 보관한다. 크기는 distances 와 같고 방향만 다르다.
            // SignedDistanceTo 는 DistanceTo 와 동일한 sqrt 를 계산한 뒤 부호만 붙이므로,
            // Math.Abs 를 취하면 DistanceTo 와 비트 단위로 같은 값이 된다.
            // 덕분에 기존 기대값과 순차/병렬 동등성이 그대로 유지된다.
            var signed = new double[points.Length];

            // ── 1단계: 거리 계산. 여기만 모드에 따라 갈린다. ──────────────────
            if (mode == AnalysisMode.Sequential)
            {
                for (int i = 0; i < points.Length; i++)
                {
                    double v = _surface.SignedDistanceTo(points[i]);
                    signed[i] = v;
                    distances[i] = Math.Abs(v);
                }
            }
            else
            {
                // 각 반복이 자기 인덱스에만 쓴다. 공유 상태 없음 → 락 없음.
                Parallel.For(0, points.Length, new ParallelOptions
                {
                    CancellationToken = cancellationToken
                },
                i =>
                {
                    double v = _surface.SignedDistanceTo(points[i]);
                    signed[i] = v;
                    distances[i] = Math.Abs(v);
                });
            }

            // ── 2단계: 집계. 항상 순차. 모드와 무관하게 동일한 코드 경로. ──────
            return Aggregate(distances, signed, tolerance, mode);
        }

        /// <summary>
        /// 이미 계산된 거리 배열을 <b>다른 공차로 다시 분류</b>한다.
        /// 거리를 재계산하지 않으므로 공차 슬라이더 같은 기능의 기반이 된다.
        /// </summary>
        public AnalysisResult Reclassify(AnalysisResult source, ToleranceSpec tolerance)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (tolerance == null) throw new ArgumentNullException(nameof(tolerance));
            return Aggregate(source.Distances, source.SignedDistances, tolerance, source.Mode);
        }

        /// <summary>
        /// 분류와 통계. <b>두 모드가 공유하는 단일 경로</b>라서 집계 결과의 비교 가능성이 유지된다.
        /// </summary>
        private static AnalysisResult Aggregate(double[] distances, double[] signedDistances,
                                                ToleranceSpec tolerance, AnalysisMode mode)
        {
            var classes = new DeviationClass[distances.Length];

            double sum = 0.0;
            double max = double.NegativeInfinity;
            int pass = 0, near = 0, fail = 0;

            // 인덱스 0부터 순서대로. 덧셈 순서가 고정되므로 평균이 결정적이다.
            for (int i = 0; i < distances.Length; i++)
            {
                double d = distances[i];
                sum += d;
                if (d > max) max = d;

                DeviationClass c = tolerance.Classify(d);
                classes[i] = c;

                switch (c)
                {
                    case DeviationClass.Fail: fail++; break;
                    case DeviationClass.NearLimit: near++; break;
                    default: pass++; break;
                }
            }

            double mean = sum / distances.Length;

            return new AnalysisResult(distances, signedDistances, classes, mean, max,
                                      pass, near, fail, tolerance, mode);
        }

        private static void ValidateInput(Point3D[] points, ToleranceSpec tolerance)
        {
            if (points == null) throw new ArgumentNullException(nameof(points));
            if (tolerance == null) throw new ArgumentNullException(nameof(tolerance));

            // 빈 입력 정책: 명시적으로 거절한다.
            // 평균이 0/0 = NaN 이 되고, "점이 0개인데 합격"이라는 무의미한 결과가 나온다.
            if (points.Length == 0)
                throw new ArgumentException("입력 점군이 비어 있습니다.", nameof(points));

            // NaN/Infinity 는 입구에서 막는다.
            // NaN 은 모든 비교가 false 라서 공차 판정을 조용히 통과하고,
            // NaN != NaN 이므로 순차/병렬 비트 비교도 깨뜨린다.
            for (int i = 0; i < points.Length; i++)
            {
                if (!points[i].IsFinite)
                    throw new ArgumentException(
                        $"{i}번 점의 좌표가 유한하지 않습니다: {points[i]}", nameof(points));
            }
        }
    }
}
