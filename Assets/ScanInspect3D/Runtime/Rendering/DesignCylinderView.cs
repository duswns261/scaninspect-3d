using ScanInspect3D.Core.Geometry;
using UnityEngine;

namespace ScanInspect3D.Runtime.Rendering
{
    /// <summary>
    /// 설계 원통을 화면에 표시한다. Transform 을 <b>Core 의 설계 파라미터로부터 계산</b>해서
    /// 손으로 입력한 값과 계산 기준이 어긋나는 것을 막는다.
    ///
    /// Unity 기본 Cylinder 메시는 높이 2, 지름 1 (반지름 0.5), 원점 중심이다.
    /// 축 범위를 [0, L] 로 맞추려면 길이의 절반만큼 위로 올려야 한다.
    /// <code>
    ///   scale    = (2R/1000, L/2000, 2R/1000)
    ///   position = (0,       L/2000, 0)        // 단위: m,  R·L 은 mm
    /// </code>
    /// R=500, L=2000 인 기본값에서는 scale (1,1,1), position (0,1,0) 이 되어
    /// 기본 Cylinder 와 정확히 일치한다. 그래서 이 값을 설계값으로 택했다.
    ///
    /// ⚠️ <b>보이는 원통 ≠ 계산하는 원통.</b>
    /// Unity Cylinder 메시는 다각형 근사이고, 거리 계산의 기준은 수학적으로 정의된
    /// <see cref="CylinderSurface"/> 다. 분할 수 n 에서 최대 반지름 오차는 R·(1−cos(π/n)) 이며,
    /// 공차(5mm)보다 클 수 있다.
    /// </summary>
    [ExecuteAlways]
    public sealed class DesignCylinderView : MonoBehaviour
    {
        [Header("설계 파라미터 (mm) — Core 와 같은 값을 쓸 것")]
        [SerializeField, Min(0.0001f)] private float radiusMm = 500f;
        [SerializeField, Min(0.0001f)] private float lengthMm = 2000f;

        [Header("표시")]
        [Tooltip("원통 내부의 점을 확인하려면 끈다.")]
        [SerializeField] private bool visible = true;

        public float RadiusMm => radiusMm;
        public float LengthMm => lengthMm;

        /// <summary>월드 좌표 기준 원통 중심 높이 (m). 카메라 pivot 으로 쓴다.</summary>
        public Vector3 CenterWorld => transform.position;

        private void OnEnable() => Apply();

#if UNITY_EDITOR
        private void OnValidate() => Apply();
#endif

        /// <summary>설계 파라미터로부터 Transform 을 계산해 적용한다.</summary>
        public void Apply()
        {
            // mm → m. Unity 1 unit = 1 m.
            float diameterM = radiusMm * 2f / 1000f;
            float lengthM = lengthMm / 1000f;

            // 기본 Cylinder 는 높이 2 이므로 scale.y 는 목표 길이의 절반.
            transform.localScale = new Vector3(diameterM, lengthM * 0.5f, diameterM);

            // 기본 Cylinder 는 y ∈ [-1, 1]. 절반만큼 올리면 y ∈ [0, L].
            var p = transform.position;
            transform.position = new Vector3(p.x, lengthM * 0.5f, p.z);

            var r = GetComponent<Renderer>();
            if (r != null) r.enabled = visible;
        }

        /// <summary>설계 원통 표시를 켜고 끈다. 내부의 점을 확인할 때 쓴다.</summary>
        public void SetVisible(bool value)
        {
            visible = value;
            var r = GetComponent<Renderer>();
            if (r != null) r.enabled = value;
        }

        public bool IsVisible => visible;
    }
}
