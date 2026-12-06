using System;
using ScanInspect3D.Core.Geometry;
using ScanInspect3D.Core.Models;

namespace ScanInspect3D.Core.Analysis
{
    /// <summary>정합 추정 결과.</summary>
    public sealed class AlignmentEstimate
    {
        /// <summary>추정된 보정 변환. 스캔 점군에 적용하면 설계와 정렬된다.</summary>
        public RigidTransform Correction { get; }

        /// <summary>추정된 설치 오차 (보정의 반대 방향). X·Z 성분만 추정한다.</summary>
        public double EstimatedOffsetX { get; }
        public double EstimatedOffsetZ { get; }

        /// <summary>추정된 횡방향 밀림 크기 (mm).</summary>
        public double EstimatedOffsetMagnitude =>
            Math.Sqrt(EstimatedOffsetX * EstimatedOffsetX + EstimatedOffsetZ * EstimatedOffsetZ);

        /// <summary>밀린 방향 (도, +X 축 기준 반시계).</summary>
        public double EstimatedOffsetAngleDegrees =>
            Math.Atan2(EstimatedOffsetZ, EstimatedOffsetX) * 180.0 / Math.PI;

        /// <summary>추정에 실제로 쓰인 점 개수 (트리밍 후).</summary>
        public int InlierCount { get; }

        /// <summary>전체 점 개수.</summary>
        public int TotalCount { get; }

        /// <summary>트리밍 반복 횟수.</summary>
        public int Iterations { get; }

        internal AlignmentEstimate(double offsetX, double offsetZ,
                                   int inlierCount, int totalCount, int iterations)
        {
            EstimatedOffsetX = offsetX;
            EstimatedOffsetZ = offsetZ;
            InlierCount = inlierCount;
            TotalCount = totalCount;
            Iterations = iterations;
            Correction = RigidTransform.FromTranslation(-offsetX, 0.0, -offsetZ);
        }

        public override string ToString() =>
            $"추정 밀림 {EstimatedOffsetMagnitude:F2}mm " +
            $"@ {EstimatedOffsetAngleDegrees:F1}° " +
            $"(inlier {InlierCount:N0}/{TotalCount:N0}, {Iterations}회 반복)";
    }

    /// <summary>
    /// 스캔 점군이 설계 원통에서 <b>얼마나 밀려 설치됐는지</b> 추정한다.
    ///
    /// <b>핵심 아이디어</b>
    /// 원통이 횡방향으로 (tx, tz) 만큼 평행이동하면, 설계 축 기준으로 본 반경 편차가
    /// 둘레를 따라 <b>코사인 모양</b>으로 변한다. 1차 근사로
    /// <code>
    ///   dr(θ) ≈ tx·cos θ + tz·sin θ        (|t| ≪ R 일 때)
    /// </code>
    /// 이므로, 각 점의 (cos θ, sin θ) 에 대해 dr 을 최소제곱으로 맞추면 tx, tz 가 나온다.
    /// 2×2 정규방정식이라 반복 없이 닫힌 해로 풀린다.
    ///
    /// <b>왜 이것이 "정합"의 축소판인가</b>
    /// 실제 현장의 정합(Registration)은 ICP 처럼 대응점을 찾아 반복적으로 변환을 구한다.
    /// 여기서는 설계 형상이 원통이라는 것을 알고 있으므로 해석적으로 바로 구할 수 있다.
    /// <b>ICP 를 구현한 것이 아니다.</b> 형상을 아는 특수한 경우의 닫힌 해다.
    ///
    /// <b>원리적으로 추정할 수 없는 것 (gauge freedom)</b>
    /// 무한 원통이 아니라 유한 원통이어도, 측면 점군만으로는 다음을 알 수 없다.
    /// <list type="bullet">
    /// <item>축 방향(Y) 평행이동 — 원통을 축을 따라 밀어도 측면 모양이 그대로다</item>
    /// <item>축 둘레 회전 — 원통은 축 대칭이라 돌려도 구분되지 않는다</item>
    /// </list>
    /// 실제 현장에서 기준점(target)이나 끝단 플랜지 같은 특징을 함께 쓰는 이유다.
    ///
    /// <b>트리밍이 필요한 이유</b>
    /// 결함 구간은 한쪽에 몰려 있어서 최소제곱 추정을 끌어당긴다. 잔차가 큰 점을
    /// 일정 비율 버리고 다시 맞추면 결함의 영향이 줄어든다. RANSAC 같은 본격적인
    /// 강인 추정은 아니고, 가장 단순한 형태의 trimmed least squares 다.
    /// </summary>
    public sealed class AlignmentEstimator
    {
        private readonly CylinderSurface _surface;

        /// <summary>트리밍 반복 횟수. 0이면 단순 최소제곱.</summary>
        public int TrimIterations { get; set; } = 2;

        /// <summary>매 반복에서 잔차 상위 몇 비율을 버릴지 (0~0.9).</summary>
        public double TrimRatio { get; set; } = 0.25;

        public AlignmentEstimator(CylinderSurface surface)
        {
            _surface = surface ?? throw new ArgumentNullException(nameof(surface));
        }

        public AlignmentEstimate Estimate(Point3D[] points)
        {
            if (points == null) throw new ArgumentNullException(nameof(points));
            if (points.Length < 3)
                throw new ArgumentException(
                    "미지수가 2개이므로 점이 최소 3개는 있어야 한다.", nameof(points));
            if (TrimIterations < 0)
                throw new InvalidOperationException("트리밍 반복은 음수일 수 없다.");
            if (TrimRatio < 0.0 || TrimRatio > 0.9)
                throw new InvalidOperationException("트리밍 비율은 0~0.9 범위여야 한다.");

            int n = points.Length;

            // 점마다 (cos θ, sin θ, dr) 을 미리 구해둔다. 반복마다 다시 계산하지 않는다.
            var cos = new double[n];
            var sin = new double[n];
            var dr = new double[n];

            for (int i = 0; i < n; i++)
            {
                Point3D p = points[i];
                if (!p.IsFinite)
                    throw new ArgumentException($"인덱스 {i} 의 점이 유한하지 않다.", nameof(points));

                double radial = Math.Sqrt(p.X * p.X + p.Z * p.Z);
                if (radial <= 0.0)
                {
                    // 축 위의 점은 각도가 정의되지 않는다. 기여도 0으로 둔다.
                    cos[i] = 0.0; sin[i] = 0.0; dr[i] = 0.0;
                    continue;
                }

                cos[i] = p.X / radial;
                sin[i] = p.Z / radial;
                dr[i] = radial - _surface.Radius;
            }

            var active = new bool[n];
            for (int i = 0; i < n; i++) active[i] = true;
            int activeCount = n;

            double a = 0.0, b = 0.0;
            int iterationsRun = 0;

            for (int iter = 0; iter <= TrimIterations; iter++)
            {
                if (!SolveLeastSquares(cos, sin, dr, active, out a, out b))
                    break;   // 정규방정식이 특이하면 직전 해를 유지한다

                iterationsRun = iter + 1;

                if (iter == TrimIterations || TrimRatio <= 0.0) break;

                int keep = (int)Math.Round(activeCount * (1.0 - TrimRatio));
                if (keep < 3) break;

                activeCount = TrimWorstResiduals(cos, sin, dr, active, a, b, keep);
            }

            return new AlignmentEstimate(a, b, activeCount, n, iterationsRun);
        }

        /// <summary>
        /// 2×2 정규방정식을 푼다.
        /// <code>
        ///   [Σcos²   Σcos·sin] [a]   [Σdr·cos]
        ///   [Σcos·sin  Σsin² ] [b] = [Σdr·sin]
        /// </code>
        /// </summary>
        private static bool SolveLeastSquares(double[] cos, double[] sin, double[] dr,
                                              bool[] active, out double a, out double b)
        {
            double saa = 0.0, sab = 0.0, sbb = 0.0, va = 0.0, vb = 0.0;

            for (int i = 0; i < cos.Length; i++)
            {
                if (!active[i]) continue;
                double c = cos[i], s = sin[i], d = dr[i];
                saa += c * c;
                sab += c * s;
                sbb += s * s;
                va += d * c;
                vb += d * s;
            }

            double det = saa * sbb - sab * sab;

            // 점이 한 각도에 몰려 있으면 행렬이 특이해진다 (한 방향 정보가 없음).
            if (Math.Abs(det) < 1e-12)
            {
                a = 0.0; b = 0.0;
                return false;
            }

            a = (sbb * va - sab * vb) / det;
            b = (saa * vb - sab * va) / det;
            return true;
        }

        /// <summary>잔차가 큰 점을 비활성화하고 남은 개수를 돌려준다.</summary>
        private static int TrimWorstResiduals(double[] cos, double[] sin, double[] dr,
                                              bool[] active, double a, double b, int keep)
        {
            int n = cos.Length;

            var residuals = new double[n];
            int count = 0;
            for (int i = 0; i < n; i++)
            {
                if (!active[i]) continue;
                residuals[count++] = Math.Abs(dr[i] - (a * cos[i] + b * sin[i]));
            }

            if (count <= keep) return count;

            // keep 번째로 작은 잔차를 임계값으로 삼는다.
            var sorted = new double[count];
            Array.Copy(residuals, sorted, count);
            Array.Sort(sorted);
            double threshold = sorted[keep - 1];

            int remaining = 0;
            for (int i = 0; i < n; i++)
            {
                if (!active[i]) continue;
                double r = Math.Abs(dr[i] - (a * cos[i] + b * sin[i]));
                if (r <= threshold) remaining++;
                else active[i] = false;
            }

            return remaining;
        }
    }
}
