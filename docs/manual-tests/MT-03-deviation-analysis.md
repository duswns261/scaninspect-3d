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

Unity Editor 에서 `Assets/ScanInspect3D/Scenes/InspectionScene.unity` 를 열고 시작한다.
(Project 창에서 `ScanInspect3D` → `Scenes` → `InspectionScene` **더블클릭**)

### A-1. AnalysisController 붙이기

1. **Hierarchy** 창(보통 왼쪽)에서 **`SceneController`** 를 클릭한다.
2. **Inspector** 창(보통 오른쪽)이 `SceneController` 내용으로 바뀐다.
3. Inspector 를 **맨 아래까지 스크롤**해서 **`Add Component`** 버튼을 누른다.
4. 검색창에 `Analysis Controller` 를 입력한다.
5. 목록에 뜬 **`Analysis Controller`** 를 클릭한다.

→ Inspector 에 `Analysis Controller (Script)` 블록이 새로 생긴다.

### A-2. AnalysisController 참조 연결

새로 생긴 `Analysis Controller` 블록에 빈 칸이 두 개 있다. **드래그로 채운다.**

| Inspector 칸 | 무엇을 끌어다 놓는가 | 어디서 |
|---|---|---|
| `Scan Scene` | **`SceneController`** | Hierarchy |
| `Point Cloud Renderer` | **`ScanPointCloud`** | Hierarchy |

- Hierarchy 의 `SceneController` 를 **마우스로 집어서** Inspector 의 `Scan Scene` 칸 위에 놓는다.
- 같은 방식으로 `ScanPointCloud` 를 `Point Cloud Renderer` 칸에 놓는다.

> `Scan Scene` 은 자기 자신(`SceneController`)을 가리킨다. 같은 오브젝트에 두 컴포넌트가
> 붙어 있어서 그렇다 — 정상이다.

나머지 칸은 기본값 그대로 둔다.

| 칸 | 기본값 | 의미 |
|---|---|---|
| `Tolerance Mm` | `5` | 공차 T = 5mm |
| `Warn Factor` | `0.8` | 0.8T = 4mm 이상이면 주황 경고 |
| `Color Pass` | 초록 | 편차 < 4mm |
| `Color Near` | 주황 | 4mm ≤ 편차 ≤ 5mm (**합격**) |
| `Color Fail` | 빨강 | 편차 > 5mm |

### A-3. AnalysisHud 붙이기

1. Hierarchy 에서 **`SceneController`** 가 아직 선택된 상태일 것이다. 그대로 둔다.
2. Inspector 맨 아래 **`Add Component`** → `Analysis Hud` 검색 → 클릭.
3. 새로 생긴 `Analysis Hud` 블록의 칸 두 개를 채운다.

| Inspector 칸 | 무엇을 끌어다 놓는가 |
|---|---|
| `Analysis` | **`SceneController`** (Hierarchy 에서 드래그) |
| `Scan Scene` | **`SceneController`** (같은 것) |

> 둘 다 같은 오브젝트를 가리킨다. Unity 는 끌어다 놓은 오브젝트에서
> **칸의 타입에 맞는 컴포넌트를 자동으로 찾아** 연결한다. 그래서 같은 것을 놓아도
> `Analysis` 칸에는 `AnalysisController` 가, `Scan Scene` 칸에는 `ScanSceneController` 가 들어간다.

### A-4. 저장

**⌘S** 를 누른다. Hierarchy 의 씬 이름 뒤에 붙어 있던 `*` 가 사라지면 저장된 것이다.

---

## B. 기본 동작 확인

### B-1. Play

Editor 상단 가운데 **▶ (Play)** 버튼을 누른다.

**확인 (✅/❌):**
- [ ] 화면 왼쪽 위에 **검은 박스 HUD** 가 나타난다
- [ ] HUD 에 `Points: 10,000` 이 보인다 (기본 점 개수)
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
- [ ] Console 창(하단)에 `[Analysis] Sequential | 10,000 pts | ...` 로그가 한 줄 찍힌다
- [ ] Console 에 **빨간 에러가 없다**

**기대 수치** (기본 설정, 시드 고정이므로 매번 같아야 한다):

| 항목 | 기대값 |
|---|---|
| `Max` | 약 `13.0 mm` |
| `Fail` 비율 | 약 `15%` |
| `Near` 비율 | 약 `15%` |
| `Pass` 비율 | 약 `70%` |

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
   - [ ] 이전 결과(1만 점 통계)가 **그대로 남아 있지 않다**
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
| A. 컴포넌트 연결 | ⬜ |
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
