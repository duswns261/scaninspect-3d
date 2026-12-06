using System;

namespace ScanInspect3D.Core.Models
{
    /// <summary>
    /// 강체 변환 — 설치 오차(배관이 도면 위치에서 밀리거나 기울어진 것)를 표현한다.
    ///
    /// <b>왜 강체인가</b>
    /// 배관 자체가 찌그러진 것(형상 결함)과 배관이 잘못 설치된 것(설치 오차)은 다른 문제다.
    /// 설치 오차는 물체를 변형시키지 않고 위치·자세만 바꾸므로 <b>회전 + 평행이동</b>으로
    /// 표현된다. 이 구분이 시공 정합성 검증의 출발점이다.
    ///
    /// <b>적용 순서</b>: 기울기(회전)를 먼저, 평행이동을 나중에 적용한다.
    /// 회전은 설계 원통의 <b>축 중앙</b>(0, L/2, 0)을 중심으로 한다.
    /// 끝점을 중심으로 돌리면 같은 각도라도 반대쪽 끝이 크게 움직여 비교가 어렵다.
    /// </summary>
    public readonly struct RigidTransform : IEquatable<RigidTransform>
    {
        private const double DegToRad = Math.PI / 180.0;

        /// <summary>평행이동 (mm).</summary>
        public double TranslationX { get; }
        public double TranslationY { get; }
        public double TranslationZ { get; }

        /// <summary>X축 둘레 기울기 (도). 배관 축이 YZ 평면에서 기운다.</summary>
        public double TiltXDegrees { get; }

        /// <summary>Z축 둘레 기울기 (도). 배관 축이 XY 평면에서 기운다.</summary>
        public double TiltZDegrees { get; }

        /// <summary>회전 중심의 축 방향 위치 (mm). 보통 설계 길이의 절반.</summary>
        public double PivotY { get; }

        public RigidTransform(double translationX, double translationY, double translationZ,
                              double tiltXDegrees, double tiltZDegrees, double pivotY)
        {
            if (!IsFinite(translationX) || !IsFinite(translationY) || !IsFinite(translationZ))
                throw new ArgumentException("평행이동 값이 유한하지 않다.");
            if (!IsFinite(tiltXDegrees) || !IsFinite(tiltZDegrees))
                throw new ArgumentException("기울기 값이 유한하지 않다.");
            if (!IsFinite(pivotY))
                throw new ArgumentException("회전 중심이 유한하지 않다.", nameof(pivotY));

            TranslationX = translationX;
            TranslationY = translationY;
            TranslationZ = translationZ;
            TiltXDegrees = tiltXDegrees;
            TiltZDegrees = tiltZDegrees;
            PivotY = pivotY;
        }

        /// <summary>아무것도 바꾸지 않는 변환. 정합이 완벽한 상태.</summary>
        public static RigidTransform Identity => new RigidTransform(0, 0, 0, 0, 0, 0);

        /// <summary>평행이동만 있는 변환.</summary>
        public static RigidTransform FromTranslation(double x, double y, double z) =>
            new RigidTransform(x, y, z, 0, 0, 0);

        /// <summary>변환이 실질적으로 항등인가 (전부 0인가).</summary>
        public bool IsIdentity =>
            TranslationX == 0.0 && TranslationY == 0.0 && TranslationZ == 0.0
            && TiltXDegrees == 0.0 && TiltZDegrees == 0.0;

        /// <summary>평행이동 크기 (mm).</summary>
        public double TranslationMagnitude =>
            Math.Sqrt(TranslationX * TranslationX
                    + TranslationY * TranslationY
                    + TranslationZ * TranslationZ);

        public Point3D Apply(Point3D p)
        {
            // 1) 회전 중심으로 옮긴다
            double x = p.X;
            double y = p.Y - PivotY;
            double z = p.Z;

            // 2) 기울기 적용 (X축 회전 → Z축 회전)
            if (TiltXDegrees != 0.0)
            {
                double a = TiltXDegrees * DegToRad;
                double c = Math.Cos(a), s = Math.Sin(a);
                double ny = y * c - z * s;
                double nz = y * s + z * c;
                y = ny; z = nz;
            }

            if (TiltZDegrees != 0.0)
            {
                double a = TiltZDegrees * DegToRad;
                double c = Math.Cos(a), s = Math.Sin(a);
                double nx = x * c - y * s;
                double ny = x * s + y * c;
                x = nx; y = ny;
            }

            // 3) 중심을 되돌리고 평행이동
            return new Point3D(x + TranslationX,
                               y + PivotY + TranslationY,
                               z + TranslationZ);
        }

        /// <summary>
        /// 역변환. 평행이동을 먼저 빼고 반대 방향으로 회전한다.
        /// 적용 순서가 뒤집히므로 Z축 회전을 먼저 되돌린다.
        /// </summary>
        public RigidTransform Inverse()
        {
            // 회전이 없으면 평행이동만 뒤집으면 된다 (대부분의 경우).
            if (TiltXDegrees == 0.0 && TiltZDegrees == 0.0)
                return new RigidTransform(-TranslationX, -TranslationY, -TranslationZ,
                                          0, 0, PivotY);

            // 회전이 있으면 단일 RigidTransform 으로는 정확히 표현되지 않는다
            // (회전과 평행이동의 순서가 바뀌기 때문). 그 경우는 지원하지 않는다.
            throw new NotSupportedException(
                "기울기가 있는 변환의 역변환은 이 구조체로 표현되지 않는다. " +
                "ApplyInverse 를 쓰거나 회전을 0으로 두어야 한다.");
        }

        /// <summary>
        /// 이 변환의 역을 점에 적용한다. <see cref="Inverse"/> 와 달리
        /// 기울기가 있어도 동작한다.
        /// </summary>
        public Point3D ApplyInverse(Point3D p)
        {
            // Apply 의 역순: 평행이동 제거 → Z축 역회전 → X축 역회전
            double x = p.X - TranslationX;
            double y = p.Y - TranslationY - PivotY;
            double z = p.Z - TranslationZ;

            if (TiltZDegrees != 0.0)
            {
                double a = -TiltZDegrees * DegToRad;
                double c = Math.Cos(a), s = Math.Sin(a);
                double nx = x * c - y * s;
                double ny = x * s + y * c;
                x = nx; y = ny;
            }

            if (TiltXDegrees != 0.0)
            {
                double a = -TiltXDegrees * DegToRad;
                double c = Math.Cos(a), s = Math.Sin(a);
                double ny = y * c - z * s;
                double nz = y * s + z * c;
                y = ny; z = nz;
            }

            return new Point3D(x, y + PivotY, z);
        }

        private static bool IsFinite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

        public bool Equals(RigidTransform other) =>
            TranslationX.Equals(other.TranslationX)
            && TranslationY.Equals(other.TranslationY)
            && TranslationZ.Equals(other.TranslationZ)
            && TiltXDegrees.Equals(other.TiltXDegrees)
            && TiltZDegrees.Equals(other.TiltZDegrees)
            && PivotY.Equals(other.PivotY);

        public override bool Equals(object obj) => obj is RigidTransform t && Equals(t);

        public override int GetHashCode()
        {
            unchecked
            {
                int h = TranslationX.GetHashCode();
                h = (h * 397) ^ TranslationY.GetHashCode();
                h = (h * 397) ^ TranslationZ.GetHashCode();
                h = (h * 397) ^ TiltXDegrees.GetHashCode();
                h = (h * 397) ^ TiltZDegrees.GetHashCode();
                return h;
            }
        }

        public override string ToString() =>
            IsIdentity
                ? "RigidTransform(항등)"
                : $"RigidTransform(dx={TranslationX:F2} dy={TranslationY:F2} dz={TranslationZ:F2} mm, " +
                  $"tiltX={TiltXDegrees:F3}° tiltZ={TiltZDegrees:F3}°)";
    }
}
