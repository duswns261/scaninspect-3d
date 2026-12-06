using UnityEngine;

namespace ScanInspect3D.Runtime.CameraControl
{
    /// <summary>
    /// pivot 을 중심으로 카메라를 공전(Orbit)시키는 뷰어용 카메라 조작.
    ///
    /// <b>핵심 개념 — 객체를 돌리는 것이 아니라 카메라를 옮긴다</b>
    /// 설계 원통과 점군은 월드 좌표에 고정돼 있어야 한다. 계산의 기준이기 때문이다.
    /// 화면에서 "모델이 돌아가는 것처럼" 보이는 것은 카메라가 구면 위를 움직인 결과다.
    ///
    /// 카메라 위치는 구면좌표(yaw, pitch, distance)로 보관하고
    /// 매 프레임 직교좌표로 변환해 Transform 에 적용한다.
    /// 그래서 짐벌락이나 회전 누적 오차가 생기지 않는다.
    ///
    /// 입력은 레거시 Input Manager 를 쓴다 (Active Input Handling = Input Manager (Old)).
    /// 맥 트랙패드를 고려해 Option(Alt)+좌클릭 드래그도 Orbit 으로 받는다.
    /// </summary>
    [RequireComponent(typeof(UnityEngine.Camera))]
    public sealed class OrbitCameraController : MonoBehaviour
    {
        [Header("바라보는 지점")]
        [Tooltip("비워 두면 Start 시점의 pivot 값을 그대로 쓴다.")]
        [SerializeField] private Transform pivotTarget;
        [SerializeField] private Vector3 pivot = new Vector3(0f, 1f, 0f);

        [Header("초기 자세")]
        [SerializeField] private float distance = 5f;
        [SerializeField] private float yaw = 35f;
        [SerializeField] private float pitch = 15f;

        [Header("제한")]
        [SerializeField] private float minDistance = 0.5f;
        [SerializeField] private float maxDistance = 50f;
        [Tooltip("극점에서 뒤집히지 않도록 pitch 를 제한한다.")]
        [SerializeField] private float minPitch = -85f;
        [SerializeField] private float maxPitch = 85f;

        [Header("감도")]
        [SerializeField] private float orbitSpeed = 0.25f;
        [SerializeField] private float panSpeed = 0.0025f;
        [SerializeField] private float zoomSpeed = 0.5f;

        // Reset 으로 되돌릴 최초 상태
        private Vector3 _homePivot;
        private float _homeDistance;
        private float _homeYaw;
        private float _homePitch;

        private Vector3 _lastMousePosition;

        private void Start()
        {
            if (pivotTarget != null) pivot = pivotTarget.position;

            _homePivot = pivot;
            _homeDistance = distance;
            _homeYaw = yaw;
            _homePitch = pitch;

            ApplyTransform();
        }

        private void Update()
        {
            Vector3 mouse = Input.mousePosition;
            Vector3 delta = mouse - _lastMousePosition;
            _lastMousePosition = mouse;

            bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

            // Orbit: 우클릭 드래그 또는 Option+좌클릭 드래그(트랙패드 대응)
            bool orbiting = Input.GetMouseButton(1) || (alt && Input.GetMouseButton(0));

            // Pan: 가운데 버튼 드래그 또는 Shift+좌클릭 드래그
            bool panning = Input.GetMouseButton(2) || (shift && Input.GetMouseButton(0));

            if (orbiting && !panning)
            {
                yaw += delta.x * orbitSpeed;
                pitch -= delta.y * orbitSpeed;
                pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            }
            else if (panning)
            {
                // 화면 기준으로 pivot 을 옮긴다. 거리에 비례시켜야 멀리서도 체감이 같다.
                float scale = panSpeed * distance;
                pivot -= transform.right * (delta.x * scale);
                pivot -= transform.up * (delta.y * scale);
            }

            float scroll = Input.mouseScrollDelta.y;
            if (!Mathf.Approximately(scroll, 0f))
            {
                // 거리에 비례해 줄여야 가까이서 과도하게 튀지 않는다.
                distance -= scroll * zoomSpeed * Mathf.Max(0.1f, distance * 0.2f);
                distance = Mathf.Clamp(distance, minDistance, maxDistance);
            }

            if (Input.GetKeyDown(KeyCode.R)) ResetView();
            if (Input.GetKeyDown(KeyCode.F)) Fit();

            ApplyTransform();
        }

        /// <summary>구면좌표(yaw, pitch, distance) → 월드 위치. 매 프레임 새로 계산한다.</summary>
        private void ApplyTransform()
        {
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 offset = rotation * new Vector3(0f, 0f, -distance);

            transform.position = pivot + offset;
            transform.rotation = rotation;
        }

        /// <summary>최초 상태로 되돌린다. (단축키 R)</summary>
        public void ResetView()
        {
            pivot = _homePivot;
            distance = _homeDistance;
            yaw = _homeYaw;
            pitch = _homePitch;
            ApplyTransform();
        }

        /// <summary>
        /// 지정한 구(bounds)가 화면에 들어오도록 거리를 맞춘다. (단축키 F)
        /// 세로 FOV 와 화면 종횡비 중 더 빡빡한 쪽을 기준으로 삼아야 잘리지 않는다.
        /// </summary>
        public void Fit(Bounds bounds)
        {
            var cam = GetComponent<UnityEngine.Camera>();
            pivot = bounds.center;

            float radius = bounds.extents.magnitude;
            if (radius <= 0.0001f) radius = 1f;

            float vFovRad = cam.fieldOfView * Mathf.Deg2Rad;
            float hFovRad = 2f * Mathf.Atan(Mathf.Tan(vFovRad * 0.5f) * cam.aspect);
            float limiting = Mathf.Min(vFovRad, hFovRad);

            // 약간의 여백(1.15배)을 둔다.
            distance = Mathf.Clamp(radius / Mathf.Sin(limiting * 0.5f) * 1.15f,
                                   minDistance, maxDistance);
            ApplyTransform();
        }

        /// <summary>씬의 Renderer 들을 모두 감싸는 범위로 Fit 한다.</summary>
        public void Fit()
        {
            var renderers = FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            if (renderers == null || renderers.Length == 0) return;

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);

            Fit(bounds);
        }

        /// <summary>
        /// 시선 방향을 직접 지정한다. 거리와 pivot 은 유지한다.
        /// 자동 캡처에서 특정 결함 영역이 보이는 각도를 재현하기 위해 쓴다.
        /// pitch 는 뒤집힘을 막기 위해 설정된 범위로 clamp 된다.
        /// </summary>
        public void SetYawPitch(float yawDegrees, float pitchDegrees)
        {
            yaw = yawDegrees;
            pitch = Mathf.Clamp(pitchDegrees, minPitch, maxPitch);
            ApplyTransform();
        }

        /// <summary>pivot 을 외부에서 지정한다 (예: 설계 원통 중심).</summary>
        public void SetPivot(Vector3 worldPosition, bool makeHome = true)
        {
            pivot = worldPosition;
            if (makeHome) _homePivot = worldPosition;
            ApplyTransform();
        }
    }
}
