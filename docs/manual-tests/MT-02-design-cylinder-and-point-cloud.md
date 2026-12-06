# MT-02 — 설계 원통 + 합성 점군 + 카메라

| | |
|---|---|
| **단계** | STEP 02 (금요일 12/4) |
| **목적** | 설계 원통과 재현 가능한 점군이 겹쳐 보이고, 카메라 조작이 동작하는지 확인 |
| **선행** | [MT-01 ✅ PASS](MT-01-point-render-smoke-test.md) · 코드 컴파일 0 오류 · EditMode **19/19 PASS** |
| **상태** | ✅ **PASS (2026-12-06)** — 결과: [`records/MT-02-result.md`](../records/MT-02-result.md) |
| **배경 지식** | [study/02 §7–8](../study/02-deviation-distance-math.md) — 원통 Transform과 점군 생성 원리 |

> ⚠️ **이 단계의 색상은 "생성 구간" 기준이다.** 거리를 계산해서 판정한 결과가 아니다.
> 실제 편차 계산은 STEP 03에서 추가한다. 혼동하면 "편차를 계산했다"고 잘못 말하게 된다.

---

## A. 스모크 테스트 오브젝트 정리

- [ ] **A-1** Hierarchy에서 **`PointCloud`** 선택 → **Delete**
  (STEP 01 전용이었다. 새로 만든다.)

씬에 `Main Camera`와 `Directional Light`만 남으면 된다.

---

## B. 설계 원통

- [ ] **B-1** `GameObject > 3D Object > Cylinder` → 이름 **`DesignCylinder`**
- [ ] **B-2** `Add Component` → **`Design Cylinder View`**
  - `Radius Mm` = `500`, `Length Mm` = `2000`
- [ ] **B-3** Inspector의 Transform이 **자동으로** 아래가 되는지 확인

| | 기대값 | 이유 |
|---|---|---|
| Position | `(0, 1, 0)` | 기본 Cylinder는 y∈[−1,1]. 1 올리면 y∈[0,2] |
| Scale | `(1, 1, 1)` | 기본 지름 1m = 반지름 0.5m = 500mm ✅ |

> 직접 입력하는 게 아니라 **스크립트가 설계값에서 계산해 넣는다.**
> 손으로 적은 값과 계산 기준이 어긋나는 사고를 막는 장치다.
> `Radius Mm`을 300으로 바꿔 보면 Scale이 즉시 `(0.6, 1, 0.6)`으로 변한다. 확인 후 500으로 되돌릴 것.

- [ ] **B-4** 월드 기준 **y = 0 ~ 2m, 반지름 0.5m** 인지 Scene View에서 눈으로 확인

### 반투명 처리 (선택)

원통이 불투명하면 안쪽 점이 가려진다. `C` 키로 껐다 켤 수 있으므로 지금은 기본 Material 그대로 두어도 된다.

---

## C. 점군 오브젝트

- [ ] **C-1** `GameObject > Create Empty` → 이름 **`ScanPointCloud`**, Position `(0, 0, 0)`
- [ ] **C-2** `Add Component` → **`Point Cloud Renderer`**
  (`Mesh Filter` / `Mesh Renderer` 자동 추가)
- [ ] **C-3** `Mesh Renderer > Materials > Element 0` 에 **`PointCloudMat`** 드래그
  (MT-01에서 만든 것. `PSIZE`를 쓰는 그 Material이다)

---

## D. 씬 컨트롤러

- [ ] **D-1** `GameObject > Create Empty` → 이름 **`SceneController`**
- [ ] **D-2** `Add Component` → **`Scan Scene Controller`**
- [ ] **D-3** Inspector의 **씬 참조** 세 칸을 Hierarchy에서 드래그해 연결

| 칸 | 연결할 오브젝트 |
|---|---|
| `Point Cloud Renderer` | `ScanPointCloud` |
| `Design Cylinder` | `DesignCylinder` |
| `Orbit Camera` | `Main Camera` |

- [ ] **D-4** 설정값 확인: `Radius Mm` 500 / `Length Mm` 2000 / `Point Count` **1000** / `Seed` 20261206

> 세 칸 중 하나라도 비면 Console에 경고가 뜬다. 빈 참조는 Unity 입문자가 가장 자주 겪는 실수다.

---

## E. 카메라

- [ ] **E-1** `Main Camera` 선택 → `Add Component` → **`Orbit Camera Controller`**
- [ ] **E-2** 값은 기본값 그대로 둔다 (Start에서 원통 중심으로 자동 조정됨)

---

## F. 판정 — ▶️ Play

- [ ] **F-1** `Cmd + S` 후 ▶️ Play → **Game View**

### 화면

| # | 확인 | 기대 |
|---|---|---|
| F-2 | 원통이 보이는가 | 세로로 선 원기둥 |
| F-3 | 점군이 원통 **표면에 붙어** 보이는가 | 원통을 감싸는 점들 |
| F-4 | 🟢 녹색 점이 대부분인가 | 약 700개 |
| F-5 | 🟠 주황 덩어리가 **한 곳**에 보이는가 | θ 30~60°, 아래쪽 (y 300~700mm) |
| F-6 | 🔴 빨강 덩어리가 **반대편**에 보이는가 | θ 180~240°, 위쪽 (y 1200~1600mm) |
| F-7 | Console 로그 | `[ScanScene] 1,000 points \| surface=CylinderSurface(R=500mm, L=2000mm...)` |
| F-8 | Console 오류 | 0건 |

> 주황·빨강은 **서로 다른 각도**에 있으므로 한 방향에서 동시에 보이지 않을 수 있다.
> 카메라를 돌려서 양쪽 다 확인할 것. 그게 F-9의 목적이기도 하다.

### 카메라 조작

| # | 조작 | 기대 |
|---|---|---|
| F-9 | **우클릭 드래그** (또는 `Option`+좌클릭 드래그) | Orbit — 원통 주위를 돈다 |
| F-10 | **스크롤** | Zoom — 가까워지고 멀어진다 |
| F-11 | `Shift`+좌클릭 드래그 (또는 가운데 버튼) | Pan — 시점이 평행 이동 |
| F-12 | **`R` 키** | Reset — 최초 시점으로 복귀 |
| F-13 | **`F` 키** | Fit — 전체가 화면에 들어옴 |
| F-14 | 극단까지 위아래로 Orbit | 뒤집히지 않음 (pitch ±85° 제한) |

### 토글과 점 개수

| # | 조작 | 기대 |
|---|---|---|
| F-15 | **`C` 키** | 설계 원통 표시 on/off. 끄면 안쪽 점까지 보인다 |
| F-16 | **`1` 키** | 1,000점 |
| F-17 | **`2` 키** | 10,000점 — 점이 촘촘해진다 |
| F-18 | **`3` 키** | **100,000점** ← 목표치. 프레임이 버티는지 확인 |

> 10만 점에서 점이 뭉개져 보이면 `PointCloudMat`의 **`Point Size`** 를 낮춘다 (6 → 2~3).
> Play 중에 실시간으로 바뀐다.

### 재현성 확인

- [ ] **F-19** ■ 정지 → ▶️ Play 다시 → **주황·빨강 덩어리가 같은 위치**에 나타나는가
  (고정 Seed의 의미. 자동 테스트로도 검증되지만 눈으로 한 번 볼 것)

---

## G. 결과 기록

- [ ] **G-1** 아래 표를 채워 `records/MT-02-result.md` 로 남긴다
- [ ] **G-2** Game View 캡처를 `screenshots/` 에 저장 (**캡처 2장차**: 설계 원통 + 점군)
- [ ] **G-3** 커밋

| 항목 | 기록 |
|---|---|
| 실행 일시 | |
| 원통 Transform 자동 설정 | ⬜ 정상 / ⬜ 이상 |
| 세 구간 위치가 설계와 일치 | ⬜ |
| 카메라 Orbit/Zoom/Pan/Reset/Fit | ⬜ |
| 1,000점 | ⬜ |
| 10,000점 | ⬜ |
| **100,000점** | ⬜ 가능 / ⬜ 불가 (실제 가능한 최대: ____) |
| 10만 점에서 체감 프레임 | |
| 채택한 Point Size | |
| 재현성 (재실행 시 동일) | ⬜ |
| Console 오류 | |

> 10만 점이 안 되면 **실패가 아니다.** 가능한 규모를 기록하는 것이 계획서의 요구사항이다
> ("실제 10만 점 렌더링이 장비 제약으로 어렵다면 1만 점 등 가능한 규모를 기록").

---

## H. 막히는 경우

| 증상 | 확인 |
|---|---|
| 점이 안 보임 | `PointCloudMat` 연결 여부 / Console의 `[ScanScene]` 로그에 점 개수 |
| 점이 원통과 어긋남 | `ScanSceneController`와 `DesignCylinderView`의 R·L 값이 같은지 |
| 점이 거대한 사각형 | Material의 Shader가 `ScanInspect3D/VertexColorUnlit` 인지 (PSIZE 필요) |
| 카메라가 안 움직임 | `Main Camera`에 `Orbit Camera Controller`가 붙었는지 |
| 원통이 점을 가림 | `C` 키로 토글 |
| Console 경고 "연결되지 않았습니다" | D-3의 세 칸 중 빈 칸 있음 |
