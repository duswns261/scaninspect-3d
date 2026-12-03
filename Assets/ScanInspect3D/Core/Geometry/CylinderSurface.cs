using System;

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
    /// 거리 계산 <c>DistanceTo()</c> 는 STEP 03 에서 추가한다.
    /// 지금은 파라미터 보관과 검증만 담당한다.
    /// </summary>
    public sealed class CylinderSurface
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

        public override string ToString() =>
            $"CylinderSurface(R={Radius}mm, L={Length}mm, axis=Y, y∈[0,{Length}])";
    }
}
