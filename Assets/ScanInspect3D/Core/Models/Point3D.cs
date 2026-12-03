using System;

namespace ScanInspect3D.Core.Models
{
    /// <summary>
    /// 공간상의 한 점. 단위는 <b>밀리미터(mm)</b>, 타입은 <b>double</b>.
    ///
    /// Unity 의 Vector3(float, 미터)와 의도적으로 분리한다.
    /// - mm: 계측 도메인의 자연스러운 단위. "편차 5mm"가 "0.005"보다 읽기 쉽고 실수가 적다.
    /// - double: float(유효숫자 ~7자리)로는 2000mm 규모에서 미세 편차 누적 오차가 생긴다.
    ///           또한 STEP 04의 순차/병렬 비트 단위 일치 검증은 계산 경로가 완전히 동일해야 하므로
    ///           타입이 섞이면 비교 자체가 무의미해진다.
    ///
    /// mm → m 변환은 Runtime 경계에서 단 한 번만 수행한다.
    /// </summary>
    public readonly struct Point3D : IEquatable<Point3D>
    {
        public double X { get; }
        public double Y { get; }
        public double Z { get; }

        public Point3D(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        /// <summary>
        /// NaN / Infinity 가 없는지 확인한다.
        ///
        /// NaN 을 입구에서 막아야 하는 이유:
        /// - NaN 은 모든 비교가 false 다. (NaN &gt; 5) 도 (NaN &lt;= 5) 도 false 라서
        ///   공차 판정을 조용히 통과하고 통계를 오염시킨다.
        /// - NaN != NaN 이므로 STEP 04의 비트 단위 동등성 검증이 깨진다.
        /// </summary>
        public bool IsFinite =>
            !double.IsNaN(X) && !double.IsInfinity(X) &&
            !double.IsNaN(Y) && !double.IsInfinity(Y) &&
            !double.IsNaN(Z) && !double.IsInfinity(Z);

        public bool Equals(Point3D other) =>
            X.Equals(other.X) && Y.Equals(other.Y) && Z.Equals(other.Z);

        public override bool Equals(object obj) => obj is Point3D p && Equals(p);

        public override int GetHashCode()
        {
            unchecked
            {
                int h = X.GetHashCode();
                h = (h * 397) ^ Y.GetHashCode();
                h = (h * 397) ^ Z.GetHashCode();
                return h;
            }
        }

        public override string ToString() =>
            $"({X:F3}, {Y:F3}, {Z:F3}) mm";
    }
}
