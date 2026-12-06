namespace ScanInspect3D.Runtime.Controllers
{
    /// <summary>점군을 어떤 기준으로 칠할지.</summary>
    public enum DeviationColorMode
    {
        /// <summary>공차 판정 색 — 초록 합격 / 주황 경고 / 빨강 불합격.</summary>
        Classification = 0,

        /// <summary>
        /// 부호 있는 편차 — 파랑(설계면 안쪽) ↔ 흰색(0) ↔ 빨강(바깥쪽).
        /// 합격 여부가 아니라 <b>어느 방향으로 얼마나</b> 벗어났는지를 보여준다.
        /// </summary>
        SignedDeviation = 1,
    }
}
