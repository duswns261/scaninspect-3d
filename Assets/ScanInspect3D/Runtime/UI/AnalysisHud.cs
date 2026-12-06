using ScanInspect3D.Core.Analysis;
using ScanInspect3D.Runtime.Controllers;
using UnityEngine;

namespace ScanInspect3D.Runtime.UI
{
    /// <summary>
    /// 최소 HUD. 분석 실행 버튼과 통계를 표시한다.
    ///
    /// <b>왜 IMGUI(OnGUI)인가</b>
    /// uGUI Canvas 는 Inspector 에서 Canvas·EventSystem·Text·Button 을 일일이 조립해야 하고,
    /// 그 조립 과정은 이 프로젝트가 증명하려는 역량(기하 연산·동시성·검증)과 무관하다.
    /// IMGUI 는 컴포넌트 하나만 붙이면 동작하므로 남은 시간을 계산·테스트 쪽에 쓸 수 있다.
    ///
    /// 한계도 분명하다: IMGUI 는 매 프레임 레이아웃을 다시 계산해 UI 가 많아지면 느리고,
    /// 실제 제품 UI 로는 적합하지 않다. 계획서가 "최소한의 Canvas/TMP 또는 단순 디버그 HUD"
    /// 를 허용하므로 후자를 택했다.
    /// </summary>
    public sealed class AnalysisHud : MonoBehaviour
    {
        [SerializeField] private AnalysisController analysis;
        [SerializeField] private ScanSceneController scanScene;

        private GUIStyle _label;
        private GUIStyle _header;

        private void EnsureStyles()
        {
            if (_label != null) return;

            _label = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                richText = true,
                wordWrap = false,
            };
            _header = new GUIStyle(_label) { fontStyle = FontStyle.Bold, fontSize = 15 };
        }

        private void OnGUI()
        {
            if (analysis == null) return;
            EnsureStyles();

            const float width = 340f;
            GUILayout.BeginArea(new Rect(12, 12, width, 430), GUI.skin.box);

            GUILayout.Label("ScanInspect 3D", _header);
            GUILayout.Space(4);

            // ── 점군 ────────────────────────────────────────────────
            int pointCount = scanScene != null && scanScene.Points != null
                ? scanScene.Points.Length : 0;
            GUILayout.Label($"Points: <b>{pointCount:N0}</b>", _label);
            // 0.8 을 하드코딩하지 않는다 — warnFactor 는 Inspector 에서 바뀔 수 있다.
            GUILayout.Label($"Tolerance: <b>{analysis.ToleranceMm:F2} mm</b>  " +
                            $"(warn ≥ {analysis.CurrentTolerance.WarnThreshold:F2})", _label);

            GUILayout.Space(6);

            // ── 실행 ────────────────────────────────────────────────
            GUI.enabled = !analysis.IsRunning;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Run Sequential")) analysis.Run(AnalysisMode.Sequential);
            if (GUILayout.Button("Run Parallel")) analysis.Run(AnalysisMode.Parallel);
            GUILayout.EndHorizontal();
            GUI.enabled = true;

            if (analysis.IsRunning)
                GUILayout.Label("<color=#ffd24a>분석 중…</color>", _label);

            if (!string.IsNullOrEmpty(analysis.LastError))
                GUILayout.Label($"<color=#ff6b6b>{analysis.LastError}</color>", _label);

            GUILayout.Space(8);

            // ── 결과 ────────────────────────────────────────────────
            var r = analysis.LastResult;
            if (r == null)
            {
                GUILayout.Label("아직 분석하지 않았습니다.", _label);
            }
            else
            {
                GUILayout.Label($"Mode: <b>{r.Mode}</b>", _label);
                GUILayout.Label($"Mean: <b>{r.MeanDeviation:F3} mm</b>", _label);
                GUILayout.Label($"Max:  <b>{r.MaxDeviation:F3} mm</b>", _label);
                GUILayout.Space(4);
                GUILayout.Label($"<color=#32c850>■</color> Pass      {r.PassCount:N0}", _label);
                GUILayout.Label($"<color=#ff9600>■</color> Near      {r.NearLimitCount:N0}", _label);
                GUILayout.Label($"<color=#e62828>■</color> Fail      <b>{r.FailCount:N0}</b>  " +
                                $"({r.FailRatio:P2})", _label);
                GUILayout.Space(4);
                GUILayout.Label($"Core compute: <b>{analysis.LastComputeMs:F2} ms</b>", _label);
                GUILayout.Label($"Color apply:  {analysis.LastApplyMs:F2} ms", _label);
            }

            GUILayout.Space(8);
            GUILayout.Label("<color=#9aa0a6>1/2/3 점 개수 · C 원통 · R 리셋 · F 핏</color>", _label);
            GUILayout.Label("<color=#9aa0a6>우클릭 Orbit · 스크롤 Zoom · Shift+드래그 Pan</color>", _label);

            GUILayout.EndArea();
        }
    }
}
