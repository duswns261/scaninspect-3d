using System;
using ScanInspect3D.Core.Models;

namespace ScanInspect3D.Core.Geometry
{
    /// <summary>
    /// 설계 기준이 되는 <b>유한 원통의 측면(lateral surface)</b>.
    /// 이 프로젝트에서 설계 파라미터의 <b>단일 기준(single source of truth)</b>이며,
    /// 화면에 표시되는 Unity Cylinder 의 Transform 도 이 값으로부터 계산한다.
    ///
    /// 정의 (단위: mm):
    /// <code>
    ///   S = { (x, y, z) │ √(x² + z²) = Radius , 0 ≤ y ≤ Length }
    /// </code>
    ///
    /// - 축은 <b>Y축</b>, 중심축은 x=0, z=0 을 지난다. (Unity 는 Y-up)
    /// - 축 범위는 [0, Length]. 음수 영역은 포함하지 않는다.
    /// - <b>끝단 원판(cap)은 제외한다.</b> 끝단을 벗어난 점의 거리는
    ///   가장자리 원(rim)까지의 거리가 되며, 솔리드 원통까지의 거리와 다르다.
    ///   이 제약은 README 에 명시한다.
    ///
    /// </summary>
    public sealed class CylinderSurface : IDesignSurface
    {
        /// <summary>반지름 (mm). 양수여야 한다.</summary>
        public double Radius { get; }

        /// <summary>축 방향 길이 (mm). 축 범위는 [0, Length]. 양수여야 한다.</summary>
        public double Length { get; }

        public CylinderSurface(double radius, double length)
        {
            if (double.IsNaN(radius) || double.IsInfinity(radius))
                throw new ArgumentException("반지름이 유한한 값이 아닙니다.", nameof(radius));
            if (double.IsNaN(length) || double.IsInfinity(length))
                throw new ArgumentException("길이가 유한한 값이 아닙니다.", nameof(length));
            if (radius <= 0.0)
                throw new ArgumentOutOfRangeException(nameof(radius), radius, "반지름은 0보다 커야 합니다.");
            if (length <= 0.0)
                throw new ArgumentOutOfRangeException(nameof(length), length, "길이는 0보다 커야 합니다.");

            Radius = radius;
            Length = length;
        }

        /// <summary>이 프로젝트의 기본 설계값: 반지름 500mm, 길이 2,000mm.</summary>
        public static CylinderSurface CreateDefault() => new CylinderSurface(500.0, 2000.0);

        /// <summary>
        /// 점에서 <b>유한 원통 측면</b>까지의 최단 거리 (mm).
        ///
        /// <b>유도 — 3차원 문제를 2차원으로 줄인다</b>
        /// (1) 원통은 Y축 기준으로 회전 대칭이다. 따라서 점 p 에서 가장 가까운 표면점은
        ///     p 와 <b>같은 각도 θ</b> 에 있다. 다른 각도로 가면 반드시 멀어진다.
        ///     각도를 고민할 필요가 사라지므로 문제가 (r, y) 평면으로 축소된다.
        /// (2) 그 평면에서 원통 측면은 <b>수직 선분</b> r = Radius, 0 ≤ y ≤ Length 다.
        ///     점에서 선분까지의 거리는 직교하는 두 성분으로 분해된다.
        ///       · 반경 방향: |r − Radius|
        ///       · 축 방향:   y 를 [0, Length] 로 clamp 한 값과의 차이
        ///     두 성분이 직교하므로 피타고라스로 합친다.
        ///
        /// <code>
        ///   r  = √(x² + z²)
        ///   dr = r − Radius               // 안쪽이면 음수
        ///   dy = max(0, −y, y − Length)   // 축 범위 안이면 0
        ///   d  = √(dr² + dy²)
        /// </code>
        ///
        /// <b>unsigned distance 다.</b> dr 을 제곱하므로 안쪽/바깥쪽 방향 정보는 사라진다.
        /// 공차 판정에는 크기만 필요하다. 방향(함몰 vs 팽창)이 필요하면
        /// dr 의 부호를 따로 보관하면 되며, 그것은 이번 범위 밖이다.
        ///
        /// <b>끝단 원판(cap)은 포함하지 않는다.</b> 축 범위를 벗어난 점의 거리는
        /// 가장자리 원(rim)까지의 거리가 된다. 예를 들어 R=500, L=2000 에서 점 (0, 2100, 0) 은
        /// 측면 기준 약 509.9mm 이지만, cap 이 있었다면 100mm 였을 것이다.
        /// 틀린 값이 아니라 <b>정의가 다른 값</b>이며, 이 제약은 README 에 명시한다.
        ///
        /// 스레드 안전: 가변 상태가 없으므로 Parallel.For 에서 동시에 호출해도 안전하다.
        /// </summary>
        public double DistanceTo(Point3D point)
        {
            double radial = Math.Sqrt(point.X * point.X + point.Z * point.Z);
            double dr = radial - Radius;

            // y 가 [0, Length] 안에 있으면 0, 벗어난 만큼만 양수가 된다.
            double dy = Math.Max(0.0, Math.Max(-point.Y, point.Y - Length));

            return Math.Sqrt(dr * dr + dy * dy);
        }

        /// <summary>
        /// 부호 있는 편차. 크기는 <see cref="DistanceTo"/> 와 동일하고,
        /// 부호는 <b>반경 방향</b>으로 정한다 — 설계 반지름보다 밖이면 +, 안이면 −.
        ///
        /// 축 범위를 벗어난 점도 반경 방향 부호를 따른다. 한 가지 기준으로 통일해야
        /// 색상 매핑이 연속적이기 때문이다.
        /// </summary>
        public double SignedDistanceTo(Point3D point)
        {
            double radial = Math.Sqrt(point.X * point.X + point.Z * point.Z);
            double dr = radial - Radius;
            double dy = Math.Max(0.0, Math.Max(-point.Y, point.Y - Length));

            double magnitude = Math.Sqrt(dr * dr + dy * dy);
            return dr < 0.0 ? -magnitude : magnitude;
        }

        public override string ToString() =>
            $"CylinderSurface(R={Radius}mm, L={Length}mm, axis=Y, y∈[0,{Length}])";
    }
}
