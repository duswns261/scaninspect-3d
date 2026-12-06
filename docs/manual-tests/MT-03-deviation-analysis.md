# MT-03 — 편차 분석, 공차 판정, 순차/병렬 실행

| | |
|---|---|
| **목적** | 설계면 대비 편차 계산 결과가 화면에 정확히 반영되는지, 순차/병렬이 **같은 결과**를 내는지 확인 |
| **선행 조건** | MT-02 PASS |
| **읽어둘 문서** | [study/03 — 순차/병렬 처리와 결정성](../study/03-concurrency-and-determinism.md) |

## 이 문서의 현재 상태 — 대부분 자동화됐다

처음에는 전부 손으로 하는 절차서였다. 지금은 **대부분 PlayMode 테스트로 옮겼다.**
Unity 를 배치모드로 돌리면 Play 모드가 실제로 실행되므로, 사람이 HUD 숫자를 읽는 대신
`AnalysisResult` 를 직접 비교하고 `mesh.colors32` 를 되읽어 판정과 대조할 수 있다.
눈으로 보는 것보다 엄밀하다.

| 구간 | 상태 |
|---|---|
| A. 컴포넌트 연결 | ✅ **완료** (사람이 수행, 2026-12-06). 이후 연결이 풀리면 `SerializedReferences_AreAllWired` 가 잡아낸다 |
| B. 분석 실행·통계·색상·10만 점·중복 실행 | ✅ **자동화** → [records/step-03-playmode.md](../records/step-03-playmode.md) |
| C. 스크린샷 | ✅ **자동화** (카메라를 RenderTexture 로 렌더해 PNG 저장 + 픽셀 검증) |
| D. 남은 사람 몫 | ⬜ **아래 E절** — 자동화로는 알 수 없는 것만 남겼다 |

A 절은 이미 끝났지만, 나중에 씬을 다시 만들거나 다른 사람이 재현할 때를 위해 그대로 둔다.

---

## A. 컴포넌트 붙이기 (한 번만)

### A-0. 지금 씬에 뭐가 들어 있는지

연결을 시작하기 전에 **현재 상태**를 알고 있어야 틀렸을 때 알아챌 수 있다.
씬 파일을 직접 읽어 확인한 내용이다.

| Hierarchy 오브젝트 | 붙어 있는 컴포넌트 |
|---|---|
| `Main Camera` | Camera, `Orbit Camera Controller` |
| `Directional Light` | Light |
| `SceneController` | `Scan Scene Controller` ← **여기에 2개를 추가한다** |
| `DesignCylinder` | Mesh Renderer, `Design Cylinder View` 등 |
| `ScanPointCloud` | Mesh Filter, Mesh Renderer, `Point Cloud Renderer` |

`AnalysisController` 와 `AnalysisHud` 는 **아직 씬에 없다.** 이번에 붙이는 것이다.

### A-1. 씬 열기

1. Unity Hub 에서 `ScanInspect3D` 프로젝트를 연다.
2. 프로젝트가 열리면 **Project 창**(기본 위치: 왼쪽 아래)을 본다.
3. `Assets` → `ScanInspect3D` → `Scenes` 폴더를 차례로 펼친다.
4. **`InspectionScene`** 을 **더블클릭**한다.

**확인:** Hierarchy 창(왼쪽 위)에 오브젝트 5개가 보인다 —
`Main Camera`, `Directional Light`, `SceneController`, `DesignCylinder`, `ScanPointCloud`.

> Hierarchy 맨 위에 `Untitled` 이라고 적혀 있으면 빈 새 씬이 열린 것이다.
> 3–4 번을 다시 한다. 저장 여부를 물으면 **Don't Save** 를 누른다.

### A-2. SceneController 선택

1. **Hierarchy** 에서 **`SceneController`** 를 **한 번 클릭**한다.
2. **Inspector 창**(기본 위치: 오른쪽)의 내용이 바뀐다.

**확인 — Inspector 에 이렇게 보여야 한다:**

```
☑ SceneController                        [Static ▾]
  Tag [Untagged ▾]        Layer [Default ▾]

▸ Transform
▾ Scan Scene Controller (Script)
    Script            ScanSceneController
    설계 치수
      Radius Mm        500
      Length Mm        2000
    점군
      Point Count      1000
      Seed             20261206
    씬 참조
      Point Cloud Renderer   ScanPointCloud (Point Cloud Renderer)
      Design Cylinder        DesignCylinder (Design Cylinder View)
      Orbit Camera           Main Camera (Orbit Camera Controller)
    표시 색상
      Color Nominal    ■ (초록)
      Color Near       ■ (주황)
      Color Out        ■ (빨강)
```

- [ ] `Scan Scene Controller (Script)` 블록이 보인다
- [ ] `씬 참조` 칸 3개가 **비어 있지 않다** (`None` 이 아니다)

> 칸이 `None (Point Cloud Renderer)` 처럼 비어 있으면 MT-02 연결이 풀린 것이다.
> 그 상태로는 MT-03 이 무의미하니 먼저 알려달라.
>
> **`Point Count` 가 `1000` 인 것이 정상이다.** 문서 B절의 기대 수치도 1,000점 기준이다.
> MT-02 에서 `2`/`3` 키로 10만 점을 봤지만, 그건 **실행 중에만** 바뀌는 값이라
> 씬에 저장되지 않았다.

### A-3. AnalysisController 추가

1. `SceneController` 가 선택된 상태를 **유지한다** (Hierarchy 에서 다른 것을 클릭하지 않는다).
2. Inspector 를 **맨 아래까지 스크롤**한다. 마우스 휠을 Inspector 위에서 아래로 굴린다.
3. 맨 아래에 가로로 긴 **`Add Component`** 버튼이 있다. **클릭**한다.
4. 작은 검색 팝업이 뜬다. 커서가 이미 검색창에 있다.
5. `analysis` 라고 **입력**한다 (영문 소문자, 공백 없이).
6. 목록에 두 개가 뜬다:
   - **`Analysis Controller`**
   - `Analysis Hud`
7. **`Analysis Controller`** 를 클릭한다.

**확인:**
- [ ] 팝업이 닫힌다
- [ ] Inspector 맨 아래에 `Analysis Controller (Script)` 블록이 새로 생겼다
- [ ] Console 창에 빨간 에러가 없다

**새 블록은 이렇게 보인다:**

```
▾ Analysis Controller (Script)
    Script            AnalysisController
    공차
      Tolerance Mm     5
      Warn Factor      ───●──────  0.8
    씬 참조
      Scan Scene             None (Scan Scene Controller)   ← 채워야 한다
      Point Cloud Renderer   None (Point Cloud Renderer)    ← 채워야 한다
    판정 색상
      Color Pass       ■ (초록)
      Color Near       ■ (주황)
      Color Fail       ■ (빨강)
```

- [ ] `Warn Factor` 가 **슬라이더**로 보이는지, 아니면 그냥 숫자 입력칸인지 **적어둔다**
  (둘 중 무엇이든 테스트는 진행한다. 아래 각주 참조)

> **각주 — 이걸 왜 확인하는가**
> `Warn Factor` 에는 `[Range(0.1f, 1f)]` 속성이 붙어 있다. Unity 문서는 이 속성을
> `float`·`int` 에만 적용된다고 명시한다. 그래서 이 필드를 `float` 로 직렬화했다.
> 슬라이더로 보이면 의도대로다. **숫자칸으로 보여도 기능상 문제는 없다** — 범위를 벗어난
> 값은 `ToleranceSpec` 이 예외로 막는다.

### A-4. AnalysisController 참조 연결 — 드래그 2번

**이 두 칸이 비어 있으면 아무것도 동작하지 않는다.** 가장 흔한 실수 지점이다.

#### 드래그 ①: `Scan Scene`

1. **Hierarchy** 창에서 **`SceneController`** 글자 위에 마우스를 올린다.
2. **왼쪽 버튼을 누른 채** 마우스를 Inspector 쪽으로 끌고 간다.
3. `Analysis Controller` 블록의 **`Scan Scene`** 칸 위로 가져간다.
4. 칸의 테두리가 **파랗게 하이라이트**되면 **버튼을 뗀다**.

**확인:** 칸이 `None (Scan Scene Controller)` → **`SceneController (Scan Scene Controller)`** 로 바뀐다.

#### 드래그 ②: `Point Cloud Renderer`

1. **Hierarchy** 에서 **`ScanPointCloud`** 를 같은 방식으로 집는다.
2. `Analysis Controller` 블록의 **`Point Cloud Renderer`** 칸에 놓는다.

**확인:** 칸이 **`ScanPointCloud (Point Cloud Renderer)`** 로 바뀐다.

> **`Scan Scene` 이 자기 자신을 가리키는 게 맞다.** `SceneController` 라는 한 오브젝트에
> `ScanSceneController` 와 `AnalysisController` 두 컴포넌트가 함께 붙어 있어서 그렇다.
> 이상해 보이지만 정상이다.

> **드래그가 안 받아들여지면**: 칸이 하이라이트되지 않고 커서에 ⊘ 표시가 나는 경우다.
> 끌고 온 오브젝트에 그 칸이 요구하는 컴포넌트가 없다는 뜻이다.
> 예: `DesignCylinder` 를 `Point Cloud Renderer` 칸에 놓으려 하면 거부된다.
> 올바른 오브젝트를 집었는지 다시 확인한다.

> **드래그 대신**: 칸 오른쪽의 작은 **⊙ (동그라미)** 아이콘을 클릭하면
> 선택 창이 뜬다. `Scene` 탭에서 해당 오브젝트를 더블클릭해도 같다.

### A-5. AnalysisHud 추가

1. **`SceneController`** 가 아직 선택되어 있다. 그대로 둔다.
2. Inspector 맨 아래 **`Add Component`** 를 다시 클릭한다.
3. `analysis` 입력 → 이번에는 **`Analysis Hud`** 를 클릭한다.

**확인:**

```
▾ Analysis Hud (Script)
    Script        AnalysisHud
    Analysis      None (Analysis Controller)    ← 채워야 한다
    Scan Scene    None (Scan Scene Controller)  ← 채워야 한다
```

- [ ] `Analysis Hud (Script)` 블록이 생겼다

### A-6. AnalysisHud 참조 연결 — 드래그 2번

**둘 다 `SceneController` 를 끌어다 놓는다.** 같은 오브젝트를 두 번 쓴다.

| 순서 | 끌어오는 것 | 놓는 칸 | 연결 후 표시 |
|---|---|---|---|
| ③ | Hierarchy 의 `SceneController` | `Analysis` | `SceneController (Analysis Controller)` |
| ④ | Hierarchy 의 `SceneController` | `Scan Scene` | `SceneController (Scan Scene Controller)` |

**확인:**
- [ ] `Analysis` 칸에 **`(Analysis Controller)`** 라고 적혀 있다
- [ ] `Scan Scene` 칸에 **`(Scan Scene Controller)`** 라고 적혀 있다
- [ ] 두 괄호 안의 이름이 **서로 다르다**

> **같은 오브젝트를 놓았는데 왜 다른 컴포넌트가 들어가는가**
> Unity 는 끌어다 놓은 GameObject 에서 **그 칸의 타입에 맞는 컴포넌트를 자동으로 찾아**
> 연결한다. `Analysis` 칸은 `AnalysisController` 타입이고 `Scan Scene` 칸은
> `ScanSceneController` 타입이라서, 같은 오브젝트에서 서로 다른 것이 잡힌다.
>
> **괄호 안 이름이 양쪽 다 같으면 ❌** — 칸을 잘못 짚은 것이다. 다시 놓는다.

### A-7. 최종 확인 — 연결 4개

Play 를 누르기 전에 Inspector 를 위에서 아래로 훑으며 확인한다.
`SceneController` 하나에 컴포넌트가 **4개**(Transform 포함) 붙어 있어야 한다.

| 컴포넌트 | 칸 | 들어가야 하는 값 |
|---|---|---|
| Scan Scene Controller | Point Cloud Renderer | `ScanPointCloud (Point Cloud Renderer)` |
| | Design Cylinder | `DesignCylinder (Design Cylinder View)` |
| | Orbit Camera | `Main Camera (Orbit Camera Controller)` |
| **Analysis Controller** | **Scan Scene** | **`SceneController (Scan Scene Controller)`** |
| | **Point Cloud Renderer** | **`ScanPointCloud (Point Cloud Renderer)`** |
| **Analysis Hud** | **Analysis** | **`SceneController (Analysis Controller)`** |
| | **Scan Scene** | **`SceneController (Scan Scene Controller)`** |

- [ ] **`None` 이라고 적힌 칸이 하나도 없다**

> `None` 이 하나라도 남아 있으면 그 기능이 조용히 죽는다. 예외도 안 나고 로그도 안 찍히는
> 경우가 있어서 — 예를 들어 `AnalysisHud` 의 `Analysis` 가 비면 HUD 자체가 그려지지 않는다 —
> **지금 확인하는 것이 Play 후에 원인을 찾는 것보다 훨씬 싸다.**

나머지 칸은 기본값 그대로 둔다.

| 칸 | 기본값 | 의미 |
|---|---|---|
| `Tolerance Mm` | `5` | 공차 T = 5mm |
| `Warn Factor` | `0.8` | 0.8T = 4mm 이상이면 주황 경고 |
| `Color Pass` | 초록 | 편차 < 4mm |
| `Color Near` | 주황 | 4mm ≤ 편차 ≤ 5mm (**합격**) |
| `Color Fail` | 빨강 | 편차 > 5mm |

### A-8. 저장

**⌘S** 를 누른다.

**확인:**
- [ ] Hierarchy 맨 위 씬 이름 뒤의 **`*` 표시가 사라졌다**

> `*` 는 저장되지 않은 변경이 있다는 뜻이다. 저장하지 않으면 Play 종료 시
> 연결이 전부 날아간다 — Play 모드 중의 변경은 종료 시 되돌려지기 때문이다.
> **반드시 Play 를 누르기 전에 저장한다.**

## B·C·D. 자동화된 항목

아래는 모두 PlayMode 테스트로 돌아간다. 손으로 할 필요가 없다.
실행 결과는 [records/step-03-playmode.md](../records/step-03-playmode.md) 에 있다.

| 원래 항목 | 대응 테스트 | 자동화가 더 나은 이유 |
|---|---|---|
| B-1 HUD 표시 | `Scene_HasRequiredComponents` | HUD 가 **그려지는지**는 못 보지만, 참조 연결은 확실히 본다 |
| B-2 순차 실행·기대 수치 | `Sequential_ProducesExpectedStatistics` | HUD 반올림(소수 3자리) 대신 `double` 원값을 비교한다 |
| B-3 색상 영역 | `Analysis_WritesClassificationColorsToMesh`, `ColorIndices_MatchClassificationPerPoint` | "뭉쳐 보인다" 대신 **색상 배열과 판정 배열의 인덱스 대응**을 전수 검사한다 |
| B-4 순차 == 병렬 | `SequentialAndParallel_AgreeInPlayMode` | 눈으로 숫자를 대조하는 대신 **비트 단위**로 비교한다 |
| B-5 10만 점 + 결과 초기화 | `Analysis_WorksAt100kPoints`, `Regenerate_InvalidatesPreviousResult` | 매번 재현된다 |
| B-6 중복 실행 방어 | `DuplicateRun_IsIgnoredWithoutError` | 사람이 "빠르게 두 번" 누르는 것보다 확실히 겹친다 |
| C 스크린샷 | `Capture_And_VerifyRenderedPixels_100k` | 저장만 하는 게 아니라 **픽셀을 세어** 세 색이 다 나왔는지 확인한다 |

추가로, 자동화하면서 **원래 없던 검사**가 생겼다.

| 테스트 | 검사하는 것 |
|---|---|
| `Analysis_DoesNotMoveVertices` | 재채색이 정점 좌표를 건드리지 않는다 (Vertex Color 를 쓰는 이유) |
| `SetTolerance_ReclassifiesWithoutRecomputing` | 공차만 바꿀 때 거리 배열을 **재사용**한다 (`ReferenceEquals`) |
| `Analysis_DoesNotThrowOnMainThread` | `await` 가 메인 스레드로 복귀했다 (복귀 실패 시 `LastError` 에 기록됨) |

---

## E. 자동화로는 알 수 없는 것 — 남은 사람 몫

전부 **보는 것**과 **만지는 것**이다. 배치모드에는 창도 마우스도 없다.

소요 시간 약 3분.

### E-1. Play 후 HUD가 실제로 그려지는가

1. Editor 에서 `InspectionScene` 을 열고 **▶ Play**.
2. 화면 왼쪽 위를 본다.

- [ ] 검은 박스 HUD 가 **보인다**
- [ ] 글자가 깨지지 않는다 (한글 포함)
- [ ] 박스 밖으로 글자가 잘리지 않는다
- [ ] `Points: 1,000`, `Tolerance: 5.00 mm (warn ≥ 4.00)` 이 보인다

> IMGUI 는 `OnGUI` 로 화면에 직접 그려서 카메라 렌더 결과에 들어가지 않는다.
> 그래서 이것만은 자동 캡처로 확인할 수 없다.

### E-2. 버튼 클릭이 동작하는가

- [ ] `Run Sequential` 을 **클릭**하면 숫자가 채워진다
- [ ] `Run Parallel` 도 마찬가지다
- [ ] 실행 중 버튼이 회색으로 비활성화된다 (10만 점에서 잘 보인다)

> 테스트는 `analysis.Run(...)` 을 코드로 호출한다. **버튼이 그 호출에 연결돼 있는지**는
> 사람이 눌러봐야 안다.

### E-3. 마우스·키보드 조작

- [ ] 우클릭 드래그로 **회전**된다
- [ ] 스크롤로 **확대/축소**된다
- [ ] Shift+드래그로 **이동**된다
- [ ] `F` 를 누르면 전체가 화면에 들어온다
- [ ] `1`/`2`/`3` 으로 점 개수가 바뀐다
- [ ] `C` 로 설계 원통이 켜지고 꺼진다

> 레거시 Input Manager 는 배치모드에서 입력 이벤트를 받지 못한다.

### E-4. Warn Factor 위젯 모양 (관찰 항목)

Inspector 의 `Analysis Controller` → `Warn Factor` 를 본다.

- [ ] **슬라이더**로 보인다 / - [ ] **숫자 입력칸**으로 보인다 ← 둘 중 하나 체크

> 왜 보는가: `[Range]` 를 쓰려고 이 필드를 `float` 으로 직렬화했다.
> 의도대로 슬라이더가 나오는지 확인하려는 것이다. 숫자칸이어도 기능 문제는 없다.
> 자세한 경위는 [records/step-03-automated.md](../records/step-03-automated.md) §3 참조.

### E-5. 스크린샷 구도 (판단)

[`screenshots/03-deviation-analysis-100k.png`](../../screenshots/03-deviation-analysis-100k.png)
를 열어본다.

- [ ] 포트폴리오에 쓸 만하다 / - [ ] 다시 잡는 게 낫다

> 자동 캡처는 360° 를 15° 간격으로 훑어 **세 색이 함께 보이는 각도**를 골랐다(yaw=150°).
> 다만 주황(각도 30~60°)과 빨강(180~240°)은 원통 반대편에 있어 한 화면에 둘 다
> 정면으로 담을 수 없다. 지금 이미지는 타협점이다.
> **보기 좋은지는 기계가 판단할 수 없다.**

---

## F. 판정

| 항목 | 결과 |
|---|---|
| A. 컴포넌트 연결 | ✅ PASS (참조 7개 전부 연결, 자동 검증됨) |
| B·C. 자동화 항목 | ✅ PASS (PlayMode 15/15) |
| E-1. HUD 표시 | ⬜ |
| E-2. 버튼 동작 | ⬜ |
| E-3. 마우스·키보드 | ⬜ |
| E-4. Warn Factor 위젯 | ⬜ 관찰 |
| E-5. 스크린샷 구도 | ⬜ 판단 |

결과는 `docs/records/MT-03-result.md` 에 적는다.
