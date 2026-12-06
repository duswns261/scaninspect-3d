namespace ScanInspect3D.Runtime.Controllers
{
    /// <summary>
    /// 화면에 무엇을 보여줄지. 시연에서 "설계 → 실측 → 편차" 순서로 넘기면
    /// 보는 사람이 각 단계가 무엇인지 분리해서 이해할 수 있다.
    /// 세 가지를 한 화면에 섞어 놓으면 "원통에 점 뿌린 그림"으로만 보인다.
    /// </summary>
    public enum SceneDisplayMode
    {
        /// <summary>설계: 기준 원통과 기준 좌표계만. 점군 없음.</summary>
        Design = 0,

        /// <summary>실측: 스캐너가 받은 점군을 판정 없는 단색으로. 설계 원통은 숨김.</summary>
        Scan = 1,

        /// <summary>편차: 점군을 판정/부호 색으로. 설계면은 기준 링으로만 남긴다.</summary>
        Deviation = 2,
    }
}
