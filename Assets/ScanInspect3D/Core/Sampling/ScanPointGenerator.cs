using System;
using ScanInspect3D.Core.Geometry;
using ScanInspect3D.Core.Models;

namespace ScanInspect3D.Core.Sampling
{
    /// <summary>각도(도)와 축 위치(mm)로 정의하는 결함 영역. 원통 측면 위의 사각 패치다.</summary>
    public readonly struct SurfacePatch
    {
        public double MinAngleDeg { get; }
        public double MaxAngleDeg { get; }
        public double MinY { get; }
        public double MaxY { get; }

        public SurfacePatch(double minAngleDeg, double maxAngleDeg, double minY, double maxY)
        {
            MinAngleDeg = minAngleDeg;
            MaxAngleDeg = maxAngleDeg;
            MinY = minY;
            MaxY = maxY;
        }

        public bool Contains(double angleDeg, double y) =>
            angleDeg >= MinAngleDeg && angleDeg < MaxAngleDeg &&
            y >= MinY && y < MaxY;
    }

    /// <summary>
    /// 합성 점군 생성 설정. 모든 값은 mm 와 도(degree) 단위.
    /// 계획서 v1.1 06절의 설계값을 기본값으로 가진다.
    /// </summary>
    public sealed class ScanGenerationOptions
    {
        public int Seed { get; set; } = 20261206;

        /// <summary>정상 구간: 오프셋 0mm, 노이즈 ±1mm → 기대 편차 0~1mm.</summary>
        public double NominalNoise { get; set; } = 1.0;

        /// <summary>경계 근접: 오프셋 +4.5mm, 노이즈 ±0.3mm → 기대 편차 4.2~4.8mm.</summary>
        public double NearOffset { get; set; } = 4.5;
        public double NearNoise { get; set; } = 0.3;

        /// <summary>공차 초과: 오프셋 +12mm, 노이즈 ±1mm → 기대 편차 11~13mm.</summary>
        public double OutOffset { get; set; } = 12.0;
        public double OutNoise { get; set; } = 1.0;

        /// <summary>경계 근접 영역: θ 30°~60°, y 300~700mm.</summary>
        public SurfacePatch NearPatch { get; set; } = new SurfacePatch(30.0, 60.0, 300.0, 700.0);

        /// <summary>공차 초과 영역: θ 180°~240°, y 1200~1600mm.</summary>
        public SurfacePatch OutPatch { get; set; } = new SurfacePatch(180.0, 240.0, 1200.0, 1600.0);

        /// <summary>전체 점 중 경계 근접 구간의 비율.</summary>
        public double NearRatio { get; set; } = 0.15;

        /// <summary>전체 점 중 공차 초과 구간의 비율.</summary>
        public double OutRatio { get; set; } = 0.15;
    }

    /// <summary>
    /// 설계 원통 측면 주변에 <b>가상 스캔 점군</b>을 생성한다.
    ///
    /// <b>핵심 성질 — 기댓값을 미리 아는 데이터</b>
    /// 점을 r = Radius + offset 위치에 놓으므로, 축 범위 안의 점은
    /// 설계 표면까지의 거리가 정확히 |offset| 이 된다.
    /// 따라서 STEP 03 의 거리 계산이 맞는지 이 데이터로 검증할 수 있다.
    ///
    /// <b>왜 구간별로 개수를 미리 배분하는가</b>
    /// θ·y 를 균일 추출한 뒤 결함 영역에 들어간 것만 분류하면,
    /// 결함 영역이 전체 표면의 일부라 표본이 거의 안 잡힌다.
    /// 세 색상이 화면에 실제로 보여야 하므로 구간별 개수를 명시적으로 배분한다.
    ///
    /// 실제 스캐너 데이터가 아니다. 합성 데이터이며 계측 정확도를 주장하지 않는다.
    /// </summary>
    public sealed class ScanPointGenerator
    {
        private const double DegToRad = Math.PI / 180.0;

        /// <summary>정상 구간 추출 시 결함 영역을 피하기 위한 재추출 최대 시도 횟수.</summary>
        private const int MaxRejectionAttempts = 64;

        private readonly CylinderSurface _surface;
        private readonly ScanGenerationOptions _options;

        public ScanPointGenerator(CylinderSurface surface, ScanGenerationOptions options)
        {
            _surface = surface ?? throw new ArgumentNullException(nameof(surface));
            _options = options ?? throw new ArgumentNullException(nameof(options));

            if (_options.NearRatio < 0.0 || _options.OutRatio < 0.0)
                throw new ArgumentOutOfRangeException(nameof(options), "구간 비율은 음수일 수 없습니다.");
            if (_options.NearRatio + _options.OutRatio >= 1.0)
                throw new ArgumentOutOfRangeException(nameof(options),
                    "결함 구간 비율의 합이 1 이상이면 정상 구간이 남지 않습니다.");
        }

        /// <summary>
        /// 점 <paramref name="count"/> 개를 생성한다.
        /// 같은 Seed 와 같은 설정이면 항상 같은 배열을 반환한다.
        /// </summary>
        public ScanPoint[] Generate(int count)
        {
            if (count <= 0)
                throw new ArgumentOutOfRangeException(nameof(count), count, "점 개수는 1 이상이어야 합니다.");

            var (nominalCount, nearCount, outCount) = AllocateCounts(count);
            var random = new DeterministicRandom(_options.Seed);
            var points = new ScanPoint[count];

            int index = 0;
            // 구간 순서를 고정해야 Seed 가 같을 때 결과가 같다.
            for (int i = 0; i < nominalCount; i++) points[index++] = SampleNominal(random);
            for (int i = 0; i < nearCount; i++)
                points[index++] = SampleInPatch(random, _options.NearPatch,
                    _options.NearOffset, _options.NearNoise, ScanRegion.NearTolerance);
            for (int i = 0; i < outCount; i++)
                points[index++] = SampleInPatch(random, _options.OutPatch,
                    _options.OutOffset, _options.OutNoise, ScanRegion.OutOfTolerance);

            return points;
        }

        /// <summary>
        /// 구간별 개수를 배분한다. 점이 3개 이상이면 각 구간에 최소 1개를 보장한다.
        /// (세 색상이 실제로 생성되는지 확인하기 위한 요구사항)
        /// </summary>
        internal (int nominal, int near, int outOfTolerance) AllocateCounts(int count)
        {
            int near = (int)(count * _options.NearRatio);
            int outCount = (int)(count * _options.OutRatio);

            if (count >= 3)
            {
                if (near < 1) near = 1;
                if (outCount < 1) outCount = 1;
            }

            int nominal = count - near - outCount;

            // 비율이 커서 정상 구간이 사라지면 결함 구간에서 되돌려 받는다.
            while (nominal < 1 && count >= 3)
            {
                if (outCount > 1) { outCount--; nominal++; }
                else if (near > 1) { near--; nominal++; }
                else break;
            }

            if (nominal < 0) nominal = 0;
            return (nominal, near, outCount);
        }

        /// <summary>
        /// 정상 구간. 표면 전체에서 추출하되 결함 영역은 피한다.
        /// 재추출 횟수를 제한하므로 결과는 항상 결정적이다.
        /// </summary>
        private ScanPoint SampleNominal(DeterministicRandom random)
        {
            double angleDeg = 0.0;
            double y = 0.0;

            for (int attempt = 0; attempt < MaxRejectionAttempts; attempt++)
            {
                angleDeg = random.NextDouble(0.0, 360.0);
                y = random.NextDouble(0.0, _surface.Length);

                if (!_options.NearPatch.Contains(angleDeg, y) &&
                    !_options.OutPatch.Contains(angleDeg, y))
                {
                    break;
                }
                // 결함 영역에 걸리면 다시 뽑는다. 한도를 넘으면 마지막 값을 그대로 쓴다
                // (겹침은 시각화에만 영향을 주고 거리 계산의 정확성은 손상되지 않는다).
            }

            double offset = random.NextSymmetric(_options.NominalNoise);
            return Build(angleDeg, y, offset, ScanRegion.Nominal);
        }

        /// <summary>지정한 패치 안에서 추출하고 오프셋과 노이즈를 적용한다.</summary>
        private ScanPoint SampleInPatch(DeterministicRandom random, SurfacePatch patch,
                                        double baseOffset, double noise, ScanRegion region)
        {
            double angleDeg = random.NextDouble(patch.MinAngleDeg, patch.MaxAngleDeg);
            double y = random.NextDouble(patch.MinY, patch.MaxY);
            double offset = baseOffset + random.NextSymmetric(noise);
            return Build(angleDeg, y, offset, region);
        }

        /// <summary>
        /// 극좌표(θ, y)와 반경 오프셋을 직교좌표로 변환한다.
        /// r = Radius + offset 이므로 축 범위 안에서는 표면까지의 거리가 |offset| 이 된다.
        /// </summary>
        private ScanPoint Build(double angleDeg, double y, double offset, ScanRegion region)
        {
            double theta = angleDeg * DegToRad;
            double r = _surface.Radius + offset;

            var position = new Point3D(
                r * Math.Cos(theta),
                y,
                r * Math.Sin(theta));

            return new ScanPoint(position, region, offset);
        }
    }
}
