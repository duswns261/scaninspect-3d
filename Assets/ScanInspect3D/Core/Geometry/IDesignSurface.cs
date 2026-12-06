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

        /// <summary>
        /// 부호 있는 편차 (mm). 크기는 <see cref="DistanceTo"/> 와 같고 방향만 더한다.
        ///
        /// <b>양수 = 설계면 바깥쪽</b> (재료가 더 있음 / 배관이 설계보다 부풀음)
        /// <b>음수 = 설계면 안쪽</b> (재료가 모자람 / 배관이 설계보다 들어감)
        ///
        /// 합격 판정에는 크기만 쓰지만, 현장에서는 방향이 더 중요할 때가 많다.
        /// 깎아내면 되는 결함인지, 보강하거나 버려야 하는 결함인지가 갈리기 때문이다.
        /// </summary>
        double SignedDistanceTo(Point3D point);
    }
}
