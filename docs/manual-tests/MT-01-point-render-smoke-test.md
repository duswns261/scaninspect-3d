# MT-01 — 점 렌더링 스모크 테스트

| | |
|---|---|
| **단계** | STEP 01 (목요일 과제, 12/4로 이월) |
| **목적** | macOS Metal에서 점군을 실제로 그릴 수 있는지 판정하고 **Points / Quad 중 하나를 결정** |
| **시간 제한** | Points 검증에 **최대 30분.** 초과하면 Quad로 전환 |
| **상태** | ✅ **PASS (2026-12-04)** — 채택: `MeshTopology.Points` + `PSIZE`. 결과: [`records/MT-01-result.md`](../records/MT-01-result.md) |
| **배경 지식** | [study/01 — Mesh와 점군 렌더링](../study/01-mesh-and-point-rendering.md) |

> ⚠️ **이 테스트를 통과하기 전에는 UI나 분석 기능을 만들지 않는다.**
> 렌더링이 안 되면 그 위에 쌓은 것이 전부 무의미해진다.

---

## A. 프로젝트 열기

> ✅ **프로젝트 생성·패키지 구성·컴파일·EditMode 테스트는 커맨드라인으로 이미 완료됐다.**
> 결과: [`records/step-01-automated.md`](../records/step-01-automated.md)
> 임시 프로젝트를 만들어 병합하는 절차는 더 이상 필요 없다.

- [ ] **A-1** Unity Hub > `Projects` > **`Add project from disk`**
  → `.../3D Project/ScanInspect3D` 폴더 선택
- [ ] **A-2** 목록에 `6000.3.30f1` 로 표시되는지 확인 후 열기
- [ ] **A-3** 임포트 완료까지 대기. **Console 오류 0건** 확인

**이미 검증된 것(다시 확인할 필요 없음):** 컴파일 성공, asmdef 3개 인식, EditMode 2/2 PASS.
Project 창에서 `Core`, `Runtime`, `Tests/EditMode` 에 asmdef 아이콘이 보이면 정상이다.

## B. 씬과 오브젝트 구성

- [ ] **B-1** `File > Save As` → `Assets/ScanInspect3D/Scenes/InspectionScene.unity`
- [ ] **B-2** Material 생성
  - Project 창 `Assets/ScanInspect3D/Materials` 우클릭 > `Create > Material`
  - 이름 **`PointCloudMat`**
  - Inspector 최상단 Shader 드롭다운 > **`ScanInspect3D > VertexColorUnlit`**
  - ⚠️ 목록에 없으면 셰이더 컴파일 실패다. Console 확인
- [ ] **B-3** `GameObject > Create Empty` → 이름 **`PointCloud`**, Position `(0, 0, 0)`
- [ ] **B-4** Inspector > `Add Component` > **`Point Render Smoke Test`** 검색 후 추가
  - `MeshFilter` / `MeshRenderer`가 자동으로 같이 붙는지 확인
- [ ] **B-5** MeshRenderer > `Materials` > `Element 0` 에 **`PointCloudMat`** 드래그
- [ ] **B-6** 스크립트 설정: `Mode = Points`, `Point Count = 100`
- [ ] **B-7** `Main Camera` Position `(0, 0, -3)`, Rotation `(0, 0, 0)`
- [ ] **B-8** `Edit > Project Settings > Player > Active Input Handling` → **`Both`**
  - 변경 시 Editor 재시작 요구됨. STEP 02 카메라 조작에 필요

---

## C. Points 판정 (★ 본 시험, 30분 제한)

- [ ] **C-1** ▶️ **Play** — 반드시 **Game View**에서 확인. Scene View만 보고 통과시키지 않는다

### 판정 기준

| # | 확인 항목 | 기대값 | 결과 |
|---|---|---|---|
| C-2 | Console 1행: `GraphicsDeviceType` | **`Metal`** | |
| C-3 | Console 2행: `vertices` | `100` | |
| C-4 | Console 2행: `bounds` | Extents가 **0이 아님** | |
| C-5 | Game View에 점이 **보이는가** | 보임 | |
| C-6 | **세 색상**이 구분되는가 | 🟢 🟠 🔴 | |
| C-7 | Play 중 카메라 Z를 `-5`로 → 여전히 보이는가 | 보임 | |
| C-8 | Console 오류 | **0건** | |

**C-5 ~ C-7 중 하나라도 실패하면 → D로 간다.**

### 점이 안 보일 때 확인 순서

1. MeshRenderer의 Material이 비어 있지 않은가 (분홍색이면 셰이더 문제)
2. `bounds`의 Extents가 0이 아닌가 → 0이면 frustum culling으로 안 그려짐
3. 카메라가 점 쪽을 보고 있는가 (Position Z가 음수, Rotation 0)
4. 점이 **1픽셀로 찍혀** 안 보이는 것인가 → **이것이 Metal의 알려진 제약.** D로 간다

---

## D. Quad 대안 판정 (C 실패 시에만)

- [ ] **D-1** Inspector에서 `Mode` → **`Quad`**
- [ ] **D-2** `Quad Size` = `0.03` (안 보이면 `0.1`로 올려 본다)
- [ ] **D-3** ▶️ Play

| # | 확인 항목 | 기대값 | 결과 |
|---|---|---|---|
| D-4 | `vertices` | **400** (100점 × 4) | |
| D-5 | Game View에 사각형 점이 보이는가 | 보임 | |
| D-6 | 세 색상 구분 | 🟢 🟠 🔴 | |
| D-7 | 카메라 이동 후에도 정면을 향하는가 (빌보드) | 유지 | |
| D-8 | Console 오류 | 0건 | |

> ⚠️ 빌보드는 `Start()` 시점의 카메라 방향으로 고정된다.
> Play 중 카메라를 크게 돌리면 사각형이 기울어 보일 수 있다 —
> STEP 02에서 매 프레임 갱신하거나 Geometry Shader 대안을 검토한다. 지금은 문제없다.

---

## E. EditMode 테스트 (재확인, 선택)

커맨드라인에서 **이미 2/2 PASS**했다. Editor GUI에서도 같은 결과가 나오는지 보고 싶다면:

- [ ] `Window > General > Test Runner` > **`EditMode`** 탭 > `Run All`

| 테스트 | CLI 결과 | GUI 결과 |
|---|---|---|
| `TestAssembly_CanReference_CoreAssembly` | ✅ Passed | |
| `CoreAssembly_DoesNotReference_UnityEngine` | ✅ Passed | |

Test Runner 창의 위치와 사용법을 익혀두는 것이 목적이다. STEP 04에서 테스트가 늘어난다.

## F. 결과 기록 (필수)

- [ ] **F-1** 아래 표를 채워 [`records/environment.md`](../records/environment.md) 3절에 옮긴다
- [ ] **F-2** Game View 화면을 캡처해 `screenshots/` 에 저장
- [ ] **F-3** 커밋: `chore: validate point cloud rendering on macOS`

### 판정 결과

| 항목 | 기록 |
|---|---|
| 실행 일시 | |
| `GraphicsDeviceType` | |
| Points 모드 가시성 | ⬜ 통과 / ⬜ 실패 |
| Points 실패 사유 | |
| Quad 모드 가시성 | ⬜ 통과 / ⬜ 실패 / ⬜ 미시도 |
| **최종 채택 방식** | ⬜ Points / ⬜ Quad |
| 채택 이유 | |
| Points 검증에 쓴 시간 | 분 |
| EditMode 테스트 | ⬜ 2/2 PASS / ⬜ 실패 |
| Console 오류 | |

---

## G. 둘 다 실패한 경우

30분을 넘기고 Quad도 안 보이면 **중단하고 기록한다.**

- [ ] 시도한 내용과 Console 오류 전문을 `records/`에 남긴다
- [ ] 계획서 v1.1의 축소 기준을 적용: **Level 1~2(Core 계산 + 테스트 + 병렬 비교)** 로 범위를 줄인다
- [ ] 렌더링 없이도 Core와 NUnit 테스트만으로 "최소 성공"은 확보된다

**이것은 실패가 아니라 계획된 대응이다.** 문제를 숨기지 않고 기록하는 것이 더 중요하다.
