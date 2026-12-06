# MT-03 — 편차 분석, 공차 판정, 순차/병렬 실행

| | |
|---|---|
| **목적** | 설계면 대비 편차 계산 결과가 화면 색상으로 정확히 반영되는지, 순차/병렬이 **같은 결과**를 내는지 눈으로 확인 |
| **선행 조건** | MT-02 PASS (설계 원통 + 점군 + 카메라 동작) |
| **자동 검증과의 관계** | 수치 정확성은 EditMode 테스트가 이미 증명했다. 여기서는 **Unity 통합**(스레드 복귀, 색상 반영, HUD)만 본다 |
| **읽어둘 문서** | [study/03 — 순차/병렬 처리와 결정성](../study/03-concurrency-and-determinism.md) |
| **소요 시간** | 약 15분 |

> 수치가 맞는지는 손으로 판단하지 않는다. **색상이 올바른 위치에 나타나는지**와
> **두 모드의 숫자가 같은지**만 본다.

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

## B. 기본 동작 확인

### B-1. Play

Editor 상단 가운데 **▶ (Play)** 버튼을 누른다.

**확인 (✅/❌):**
- [ ] 화면 왼쪽 위에 **검은 박스 HUD** 가 나타난다
- [ ] HUD 에 `Points: 1,000` 이 보인다 (씬에 저장된 기본 점 개수)
- [ ] HUD 에 `Tolerance: 5.00 mm  (warn ≥ 4.00)` 이 보인다
- [ ] HUD 에 `아직 분석하지 않았습니다.` 가 보인다
- [ ] `Run Sequential` / `Run Parallel` 버튼 두 개가 보인다
- [ ] 점군은 아직 **생성기 기준 색**(STEP 02 색)으로 보인다

> HUD 가 안 보이면: A-3 의 `Analysis` 칸이 비어 있을 가능성이 가장 높다.
> Play 를 멈추고 Inspector 를 다시 확인한다.

### B-2. 순차 실행

**`Run Sequential`** 버튼을 클릭한다.

**확인:**
- [ ] HUD 에 `Mode: Sequential` 이 표시된다
- [ ] `Mean`, `Max` 가 숫자로 채워진다
- [ ] `Pass` / `Near` / `Fail` 개수의 **합이 `Points` 와 같다**
- [ ] `Core compute` 와 `Color apply` 에 ms 숫자가 찍힌다
- [ ] Console 창(하단)에 `[Analysis] Sequential | 1,000 pts | ...` 로그가 한 줄 찍힌다
- [ ] Console 에 **빨간 에러가 없다**

**기대 수치.** 시드가 `20261206` 으로 고정이라 **매번 똑같은 값**이 나와야 한다.
아래 표는 같은 Core 코드를 미리 실행해 뽑은 값이다 — HUD 숫자와 **그대로 일치해야 한다.**

| 점 개수 (키) | Mean | Max | Pass | Near | Fail |
|---|---|---|---|---|---|
| **1,000** (기본) | **2.812** mm | **12.973** mm | **700** | **150** | **150** |
| 10,000 (`2`) | 2.825 mm | 12.999 mm | 7,000 | 1,500 | 1,500 |
| 100,000 (`3`) | 2.825 mm | 13.000 mm | 70,000 | 15,000 | 15,000 |

- [ ] `Mean` 이 표의 값과 **소수점 세 자리까지 같다**
- [ ] `Max` 가 표의 값과 같다
- [ ] `Pass`/`Near`/`Fail` 이 표의 값과 **정확히 같다**

> 숫자가 다르면 ❌ — 시드나 생성 옵션이 바뀌었거나 거리 계산이 달라진 것이다. 바로 알려달라.

> 이 비율은 생성기가 의도적으로 심은 결함 비율(70/15/15)이다. 분석기가 그걸
> 되찾아내는지 보는 것이다. 숫자가 크게 다르면 ❌.

### B-3. 색상이 바뀌는지

**확인:**
- [ ] `Run Sequential` 직후 점군 색이 **다시 칠해진다** (판정 기준 색)
- [ ] **빨간 영역이 한 군데 뭉쳐 있다** — 설계상 각도 180~240°, 높이 1200~1600mm
- [ ] **주황 영역이 다른 한 군데 뭉쳐 있다** — 각도 30~60°, 높이 300~700mm
- [ ] 나머지 대부분은 초록이다
- [ ] 초록·주황·빨강이 **무작위로 섞여 있지 않다** (섞여 있으면 좌표/인덱스 대응이 깨진 것)

> 영역을 찾으려면 **우클릭 드래그**로 원통을 돌린다. `F` 를 누르면 전체가 화면에 들어온다.

### B-4. 병렬 실행 — 같은 결과가 나오는지 ★

**이게 MT-03 의 핵심 확인이다.**

1. B-2 의 `Mean`, `Max`, `Pass`, `Near`, `Fail` 숫자를 **적어둔다** (또는 스크린샷).
2. **`Run Parallel`** 버튼을 클릭한다.

**확인:**
- [ ] `Mode` 가 `Parallel` 로 바뀐다
- [ ] `Mean` 이 **소수점 세 자리까지 B-2 와 완전히 같다**
- [ ] `Max` 가 **B-2 와 완전히 같다**
- [ ] `Pass` / `Near` / `Fail` 개수가 **B-2 와 정확히 같다**
- [ ] 화면의 색상 분포가 **눈에 보이는 차이 없이 동일하다**
- [ ] Console 에 에러가 없다

> 숫자가 하나라도 다르면 ❌ — 즉시 보고. EditMode 테스트가 비트 단위 동등성을
> 이미 증명했으므로, 여기서 다르다면 Unity 통합 쪽(스냅샷, 색상 반영) 문제다.

> `Core compute` 는 **달라도 정상**이다. 그게 측정하려는 것이다.
> 다만 이 숫자는 아직 성능 주장에 쓰지 않는다 (STEP 04 에서 별도 측정).

### B-5. 10만 점에서

1. 키보드 **`3`** 을 누른다 → `Points: 100,000`
2. **확인:** HUD 의 결과가 **`아직 분석하지 않았습니다.` 로 초기화된다**
   - [ ] 이전 결과(1,000점 통계)가 **그대로 남아 있지 않다**
   - > 점군이 바뀌면 옛 통계는 무효다. 남아 있으면 ❌.
3. `Run Sequential` → `Run Parallel` 순서로 누른다.

**확인:**
- [ ] 두 모드의 `Mean`/`Max`/`Pass`/`Near`/`Fail` 이 서로 **완전히 같다**
- [ ] 버튼을 누른 순간 **에디터가 얼지 않는다** (계산이 worker 에서 돈다는 증거)
- [ ] Console 에 에러가 없다
- [ ] 10만 점에서도 빨강/주황 영역이 제자리에 뭉쳐 있다

### B-6. 중복 실행 방어

`Run Sequential` 을 **빠르게 두 번 연속** 클릭한다.

**확인:**
- [ ] 에러가 나지 않는다
- [ ] Console 에 `이미 실행 중입니다` 경고가 뜨거나, 또는 아무 일도 없다
  (10만 점이라도 계산이 매우 빨라 두 번째 클릭 시점에 이미 끝났을 수 있다 — 둘 다 정상)

### B-7. Play 종료

**▶** 버튼을 다시 눌러 Play 를 멈춘다.

**확인:**
- [ ] 종료 시 Console 에 에러가 쏟아지지 않는다
  (worker 가 돌던 중 종료되면 `_alive` 검사에 걸려 조용히 멈춰야 한다)

---

## C. 스크린샷

다음 상태로 한 장 남긴다:

- `3` 으로 10만 점
- `Run Parallel` 실행 완료 (HUD 에 통계가 채워진 상태)
- 빨간 결함 영역이 보이는 각도
- HUD 전체가 잘리지 않고 보임

**저장 위치/이름**: `screenshots/03-deviation-analysis-100k.png`

> macOS 캡처: **⌘⇧4** 로 영역 지정 → 저장 대화상자에서 ⌘⇧G 를 눌러
> 위 폴더의 **전체 경로**를 붙여넣는다.

---

## D. 판정

| 항목 | 결과 |
|---|---|
| A. 컴포넌트 연결 (4개 참조, `None` 0개) | ⬜ |
| B-1. HUD 표시 | ⬜ |
| B-2. 순차 실행 + 기대 비율 | ⬜ |
| B-3. 색상 영역 위치 | ⬜ |
| B-4. **순차 == 병렬** ★ | ⬜ |
| B-5. 10만 점 + 결과 초기화 | ⬜ |
| B-6. 중복 실행 방어 | ⬜ |
| B-7. Play 종료 정리 | ⬜ |

**하나라도 ❌ 면 STEP 04(성능 측정)로 넘어가지 않는다.**
성능 수치는 결과가 맞다는 전제 위에서만 의미가 있다.

결과는 `docs/records/MT-03-result.md` 에 적는다.
