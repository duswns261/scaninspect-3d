using ScanInspect3D.Core.Models;

namespace ScanInspect3D.Core.Geometry
{
    /// <summary>
    /// 설계 표면까지의 거리 계약.
    ///
    /// 순차 모드와 병렬 모드가 <b>반드시 같은 구현을 호출</b>해야 한다.
    /// 두 모드가 다른 코드를 타면 결과 비교 자체가 무의미해진다.
    ///
    /// 구현체는 <b>상태를 갖지 않아야 한다(stateless)</b>.
    /// Parallel.For 에서 여러 스레드가 동시에 호출하므로,
    /// 내부에 가변 필드가 있으면 경쟁 조건이 생긴다.
    /// </summary>
    public interface IDesignSurface
    {
        /// <summary>점에서 설계 표면까지의 최단 거리 (mm, 항상 0 이상).</summary>
        double DistanceTo(Point3D point);
    }
}
