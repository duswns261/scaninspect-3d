namespace ScanInspect3D.Core.Models
{
    /// <summary>
    /// 합성 점군의 점이 <b>어느 구간으로 생성되었는가</b>.
    ///
    /// ⚠️ 이것은 "생성 의도"이지 "계산된 판정 결과"가 아니다.
    /// 실제 공차 판정은 STEP 03 에서 거리를 계산한 뒤 내린다.
    /// 둘을 혼동하면 "편차를 계산했다"고 잘못 말하게 된다.
    /// 이 값은 테스트에서 기댓값을 확인하고, STEP 02 단계에서 임시로 색을 칠하는 데만 쓴다.
    /// </summary>
    public enum ScanRegion
    {
        /// <summary>설계 표면 근처. 반경 오프셋 0mm.</summary>
        Nominal = 0,

        /// <summary>공차 경계에 근접. 반경 오프셋 +4.5mm.</summary>
        NearTolerance = 1,

        /// <summary>공차 초과. 반경 오프셋 +12mm.</summary>
        OutOfTolerance = 2,
    }

    /// <summary>
    /// 생성된 합성 스캔 점 하나.
    /// 좌표와 함께 "어떻게 만들어졌는지"를 들고 다녀 검증을 쉽게 한다.
    /// </summary>
    public readonly struct ScanPoint
    {
        /// <summary>좌표 (mm).</summary>
        public Point3D Position { get; }

        /// <summary>생성 구간.</summary>
        public ScanRegion Region { get; }

        /// <summary>
        /// 적용된 반경 방향 오프셋 (mm, 부호 있음).
        ///
        /// 점을 r = Radius + offset 위치에 놓았으므로,
        /// 축 범위 [0, Length] 안에 있는 점이라면 <b>설계 표면까지의 거리가 정확히 |offset|</b> 이 된다.
        /// 즉 기댓값을 미리 아는 데이터이고, STEP 03 의 거리 계산을 이 값으로 검증할 수 있다.
        /// </summary>
        public double RadialOffset { get; }

        public ScanPoint(Point3D position, ScanRegion region, double radialOffset)
        {
            Position = position;
            Region = region;
            RadialOffset = radialOffset;
        }

        /// <summary>
        /// 좌표만 바꾼 복사본. 설치 오차(강체 변환)를 입힐 때 쓴다.
        ///
        /// <b>Region 과 RadialOffset 은 그대로 둔다.</b> 둘 다 "생성 시점에 어떤 결함을
        /// 의도했는가"를 가리키는 꼬리표이고, 배관을 통째로 옮긴다고 해서 결함 자체가
        /// 바뀌지는 않기 때문이다. 다만 설치 오차가 있으면 <b>RadialOffset 이 더 이상
        /// 설계면까지의 참값 거리가 아니게 된다</b> — 정합 후에만 다시 일치한다.
        /// </summary>
        public ScanPoint WithPosition(Point3D position) =>
            new ScanPoint(position, Region, RadialOffset);
    }
}
