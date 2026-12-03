# MT-01 — 점 렌더링 스모크 테스트

| | |
|---|---|
| **단계** | STEP 01 (목요일 과제, 12/4로 이월) |
| **목적** | macOS Metal에서 점군을 실제로 그릴 수 있는지 판정하고 **Points / Quad 중 하나를 결정** |
| **시간 제한** | Points 검증에 **최대 30분.** 초과하면 Quad로 전환 |
| **상태** | ⬜ 미실행 |
| **배경 지식** | [study/01 — Mesh와 점군 렌더링](../study/01-mesh-and-point-rendering.md) |

> ⚠️ **이 테스트를 통과하기 전에는 UI나 분석 기능을 만들지 않는다.**
> 렌더링이 안 되면 그 위에 쌓은 것이 전부 무의미해진다.

---

## A. 프로젝트 열기 (최초 1회)

제가 만든 `Assets/`와 Unity가 만드는 설정을 합쳐야 합니다.

- [ ] **A-1** Unity Hub > `New project` > 템플릿 **`3D (Built-In Render Pipeline)`**
  - Project name: `unity-template`
  - Location: `.../3D Project/ScanInspect3D`
  - ⚠️ Universal 3D(URP) 아님. **Built-In** 확인
- [ ] **A-2** 생성 후 Editor가 열리면 **그냥 닫는다**
- [ ] **A-3** → 여기서 **Claude에게 알린다.** `ProjectSettings/`와 `Packages/`를 상위로 옮기고 임시 폴더를 삭제함
- [ ] **A-4** Unity Hub > `Add project from disk` > **`ScanInspect3D`** 폴더 선택 > 열기
- [ ] **A-5** 첫 import 완료까지 대기 (수 분). Console 오류 0건 확인

**판정:** Console에 컴파일 오류가 없어야 한다. asmdef 3개가 인식되면
Project 창에서 `Core`, `Runtime`, `Tests/EditMode` 폴더에 아이콘이 붙는다.

---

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

## E. EditMode 테스트

- [ ] **E-1** `Window > General > Test Runner` > **`EditMode`** 탭
- [ ] **E-2** `Run All`

| 테스트 | 기대 | 결과 |
|---|---|---|
| `TestAssembly_CanReference_CoreAssembly` | PASS | |
| `CoreAssembly_DoesNotReference_UnityEngine` | PASS | |

실패하면 asmdef 참조 설정 문제다. 2번이 실패하면 Core에 Unity 의존성이 들어간 것이다.

---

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
