namespace ScanInspect3D.Core
{
    /// <summary>
    /// STEP 01 전용 표식 타입.
    /// Tests(EditMode) -> Core 참조가 실제로 연결됐는지, 그리고 Core 가 UnityEngine 에
    /// 의존하지 않는지 확인하기 위한 최소 타입이다. 업무 로직은 들어가지 않는다.
    /// STEP 02 에서 Point3D / IDesignSurface 가 추가되면 삭제해도 된다.
    /// </summary>
    public static class CoreAssemblyMarker
    {
        public const string AssemblyName = "ScanInspect3D.Core";
    }
}
