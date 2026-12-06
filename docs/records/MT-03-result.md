# MT-03 결과 — 편차 분석, 공차 판정, 순차/병렬 실행

**판정: PASS** (2026-12-06)

절차서: [MT-03](../manual-tests/MT-03-deviation-analysis.md)

MT-03 은 두 갈래로 나뉘어 수행됐다. 대부분은 PlayMode 테스트로 자동화했고,
배치모드에 창·마우스가 없어 자동화할 수 없는 항목만 사람이 확인했다.

| 구간 | 수행 주체 | 결과 |
|---|---|---|
| A. 컴포넌트 연결 | 사람 (Inspector 드래그 4회) | ✅ PASS |
| B·C. 분석·통계·색상·10만 점·캡처 | 자동 (PlayMode 16/16) | ✅ PASS |
| E. HUD 표시·버튼·입력·위젯 | 사람 (Editor Play) | ✅ PASS |

---

## A. 컴포넌트 연결 — PASS

`SceneController` 에 `AnalysisController` 와 `AnalysisHud` 를 추가하고 참조를 연결했다.
씬 파일을 파싱해 검증한 결과:

| 컴포넌트 | 필드 | 연결 대상 |
|---|---|---|
| ScanSceneController | pointCloudRenderer | ScanPointCloud ✅ |
| | designCylinder | DesignCylinder ✅ |
| | orbitCamera | Main Camera ✅ |
| AnalysisController | scanScene | SceneController (ScanSceneController) ✅ |
| | pointCloudRenderer | ScanPointCloud (PointCloudRenderer) ✅ |
| AnalysisHud | analysis | SceneController (AnalysisController) ✅ |
| | scanScene | SceneController (ScanSceneController) ✅ |

**`None` 0개.** 이후 이 배선은 `SerializedReferences_AreAllWired` 테스트가 지킨다.

---

## B·C. 자동화 항목 — PASS

[STEP 03 PlayMode 기록](step-03-playmode.md) 및
[STEP 04 기록](step-04-automated.md) 참조. PlayMode **16 / 16 PASS**.

---

## E. 사람이 확인한 항목 — PASS

Unity Editor Play 모드에서 직접 확인. 사용자 보고: **전 항목 문제 없음.**

### E-1. HUD 표시 — ✅

- 검은 박스 HUD 가 화면 좌측 상단에 그려진다
- 한글이 깨지지 않는다
- 박스 밖으로 글자가 잘리지 않는다
- `Points: 1,000`, `Tolerance: 5.00 mm (warn ≥ 4.00)` 표시 확인

IMGUI 는 `OnGUI` 로 화면에 직접 그려 카메라 렌더 결과에 포함되지 않으므로,
이 항목만은 자동 캡처로 확인할 수 없었다.

### E-2. 버튼 동작 — ✅

- `Run Sequential` 클릭 → 통계가 채워진다
- `Run Parallel` 클릭 → 같은 수치, `Mode` 만 변경
- 실행 중 버튼 비활성화 동작 확인

PlayMode 테스트는 `analysis.Run(...)` 을 코드로 호출한다.
**버튼이 그 호출에 실제로 연결돼 있다는 것은 이 확인으로만 증명된다.**

### E-3. 마우스·키보드 입력 — ✅

| 조작 | 결과 |
|---|---|
| 우클릭 드래그 / Alt+좌클릭 | 회전 ✅ |
| 스크롤 | 확대/축소 ✅ |
| Shift+드래그 | 이동 ✅ |
| `F` / `R` | 전체 맞춤 / 리셋 ✅ |
| `1` / `2` / `3` | 점 개수 1천 / 1만 / 10만 ✅ |
| `C` | 설계 원통 토글 ✅ |

레거시 Input Manager 는 배치모드에서 입력 이벤트를 받지 못하므로 자동화 불가 항목이었다.

### E-4. Warn Factor 위젯 — ✅ 문제 없음 (형태 미보고)

Inspector 에서 이상 없음으로 보고됐다.
다만 **슬라이더인지 숫자 입력칸인지는 보고되지 않았다.** 추정해서 적지 않는다.

기능상 차이는 없다. 범위를 벗어난 값은 `ToleranceSpec` 이 예외로 막는다.
관련 경위는 [step-03-automated.md](step-03-automated.md) §3 참조.

### E-5. 스크린샷 구도 — ✅ 채택

[`screenshots/03-deviation-analysis-100k.png`](../../screenshots/03-deviation-analysis-100k.png)
를 포트폴리오용으로 채택했다.

주황(각도 30~60°)과 빨강(180~240°)이 원통 반대편에 있어 한 화면에 둘 다 정면으로
담는 것은 기하학적으로 불가능하다. yaw=150° 는 자동 탐색이 고른 타협점이다.

---

## 종합

| 항목 | 결과 |
|---|---|
| A. 컴포넌트 연결 | ✅ PASS |
| B·C. 자동화 항목 (PlayMode 16/16) | ✅ PASS |
| E-1. HUD 표시 | ✅ PASS |
| E-2. 버튼 동작 | ✅ PASS |
| E-3. 마우스·키보드 | ✅ PASS |
| E-4. Warn Factor 위젯 | ✅ 문제 없음 (형태 미보고) |
| E-5. 스크린샷 구도 | ✅ 채택 |

**MT-03 PASS.** 계획서 8.4 의 Editor Play 수동 검증이 완료됐으므로
`v0.1.0` 태그 조건을 충족한다.
