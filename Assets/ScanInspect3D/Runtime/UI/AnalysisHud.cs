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

            // 내용이 늘어난 만큼 폭·높이를 키웠다. _label 은 wordWrap = false 라
            // 폭이 모자라면 줄이 조용히 잘린다 — 화면이 거짓을 말하는 또 하나의 경로다.
            const float width = 420f;
            GUILayout.BeginArea(new Rect(12, 12, width, 620), GUI.skin.box);

            GUILayout.Label("ScanInspect 3D — 시공 정합성 검증", _header);
            GUILayout.Label($"<color=#9aa0a6>설계 배관 Ø{scanScene?.RadiusMm * 2:N0} × " +
                            $"{scanScene?.LengthMm:N0} mm</color>", _label);
            GUILayout.Space(4);

            // ── 표시 모드 ───────────────────────────────────────────
            // 지금 보고 있는 것이 설계인지 실측인지 편차인지 화면에 적어 둔다.
            // 이것이 없으면 세 모드가 "비슷한 그림 세 장"으로 보인다.
            if (scanScene != null)
            {
                string modeText = scanScene.DisplayMode switch
                {
                    SceneDisplayMode.Design => "① 설계  <color=#9aa0a6>기준 배관과 기준 좌표계</color>",
                    SceneDisplayMode.Scan => "② 실측  <color=#9aa0a6>스캐너 점군 (색상 판정 없음)</color>",
                    _ => "③ 편차  <color=#9aa0a6>기준 대비 판정</color>",
                };
                GUILayout.Label($"<color=#7ec8ff><b>{modeText}</b></color>  " +
                                "<color=#9aa0a6>(D)</color>", _label);
            }

            GUILayout.Space(4);

            // ── 점군 ────────────────────────────────────────────────
            int pointCount = scanScene != null && scanScene.Points != null
                ? scanScene.Points.Length : 0;
            GUILayout.Label($"Points: <b>{pointCount:N0}</b>", _label);
            // 0.8 을 하드코딩하지 않는다 — warnFactor 는 Inspector 에서 바뀔 수 있다.
            GUILayout.Label($"Tolerance: <b>{analysis.ToleranceMm:F2} mm</b>  " +
                            $"(warn ≥ {analysis.CurrentTolerance.WarnThreshold:F2})", _label);

            // ── 정합 상태 ───────────────────────────────────────────
            GUILayout.Space(6);
            bool misaligned = scanScene != null && scanScene.IsMisaligned;
            GUILayout.Label(misaligned
                ? "<color=#ffd24a>설치 오차 적용됨</color>  <color=#9aa0a6>(M 키로 해제)</color>"
                : "<color=#9aa0a6>설치 오차 없음  (M 키로 적용)</color>", _label);

            GUILayout.Label(analysis.UseRegistration
                ? "<color=#7ec8ff>정합 적용</color>  <color=#9aa0a6>(A 키로 해제)</color>"
                : "<color=#ff9600>정합 미적용</color>  <color=#9aa0a6>(A 키로 적용)</color>", _label);

            var align = analysis.LastAlignment;
            if (analysis.UseRegistration && align != null)
            {
                GUILayout.Label($"  추정 밀림 <b>{align.EstimatedOffsetMagnitude:F2} mm</b> " +
                                $"@ {align.EstimatedOffsetAngleDegrees:F0}°", _label);
                GUILayout.Label($"  <color=#9aa0a6>inlier {align.InlierCount:N0}/{align.TotalCount:N0} " +
                                $"· {analysis.LastAlignMs:F1} ms</color>", _label);
            }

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
                // 검사의 결론은 숫자가 아니라 합격/불합격이다.
                bool pass = r.FailCount == 0;
                GUILayout.Label(pass
                    ? "판정: <color=#32c850><b>합격</b></color>"
                    : $"판정: <color=#e62828><b>불합격</b></color>  " +
                      $"<color=#9aa0a6>(초과 {r.FailRatio:P2})</color>", _header);
                GUILayout.Space(2);
                GUILayout.Label($"Mode: <b>{r.Mode}</b>  ·  색상 <b>{analysis.ColorMode}</b> (V)", _label);
                GUILayout.Label($"Mean: <b>{r.MeanDeviation:F3} mm</b>", _label);
                GUILayout.Label($"Max:  <b>{r.MaxDeviation:F3} mm</b>", _label);
                GUILayout.Space(4);
                // 범례에 mm 구간을 함께 적는다. 색만 있으면 무슨 뜻인지 알 수 없다.
                double t = analysis.ToleranceMm;
                double warn = analysis.CurrentTolerance.WarnThreshold;
                GUILayout.Label($"<color=#32c850>■</color> 합격      &lt; {warn:F1} mm" +
                                $"        {r.PassCount:N0}", _label);
                GUILayout.Label($"<color=#ff9600>■</color> 경고      {warn:F1} – {t:F1} mm" +
                                $"   {r.NearLimitCount:N0}", _label);
                GUILayout.Label($"<color=#e62828>■</color> 초과      &gt; {t:F1} mm" +
                                $"        <b>{r.FailCount:N0}</b>", _label);
                GUILayout.Space(4);
                GUILayout.Label($"Core compute: <b>{analysis.LastComputeMs:F2} ms</b>", _label);
                GUILayout.Label($"Color apply:  {analysis.LastApplyMs:F2} ms", _label);
            }

            GUILayout.Space(8);
            // 한 줄에 몰아넣지 않는다. 잘리면 안내가 아니라 오해가 된다.
            GUILayout.Label("<color=#9aa0a6>D 표시모드 · V 색상 · C 원통</color>", _label);
            GUILayout.Label("<color=#9aa0a6>M 설치오차 · A 정합</color>", _label);
            GUILayout.Label("<color=#9aa0a6>1/2/3/4 점 개수 (1천·1만·10만·100만)</color>", _label);
            GUILayout.Label("<color=#9aa0a6>R 리셋 · F 핏 · 우클릭 Orbit · 스크롤 Zoom</color>", _label);

            GUILayout.EndArea();
        }
    }
}
