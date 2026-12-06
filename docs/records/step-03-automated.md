# STEP 03 자동 검증 결과

대상: 편차 계산(`DeviationAnalyzer`), 공차 판정(`ToleranceSpec`), 순차/병렬 동등성.

이 문서는 **두 종류의 검증을 구분해서** 적는다.

1. **Core 선검증** — Unity 없이 Mono C# 컴파일러로 Core 를 빌드해 직접 실행
2. **Unity EditMode NUnit 실행** — 실제 Unity 배치모드 테스트 러너

둘은 같은 코드를 보지만 실행 환경이 다르다. 1번만 통과한 것을 2번 통과로 적지 않는다.

---

## 1. Core 선검증 (Unity 없이)

Unity Editor 가 켜져 있어 프로젝트가 잠겨 있는 동안, Core 어셈블리는
`noEngineReferences: true` 라서 **순수 C# 으로 단독 컴파일이 된다**는 점을 이용했다.

| 항목 | 값 |
|---|---|
| 실행 일시 | 2026-12-06 |
| 컴파일러 | Mono `csc` (`-langversion:9.0`) |
| 대상 | `Assets/ScanInspect3D/Core/**/*.cs` 전체 |
| 컴파일 결과 | **0 오류 0 경고** |
| 테스트 파일 컴파일 | `Tests/EditMode/*.cs` (Unity 의존 파일 제외) → **0 오류** |
| 실행 결과 | **34 / 34 PASS** |

> 테스트 파일을 Unity 의 `nunit.framework.dll` 에 링크해 **컴파일까지** 확인했다.
> NUnit 러너 없이 실행은 못 하므로, 동일한 주장들을 직접 실행하는 드라이버로 확인했다.

### 통과한 항목

**거리 계산 (T01–T03)**

| 입력 (mm) | 기대 | 결과 |
|---|---|---|
| (500, 1000, 0) 표면 위 | 0 | ✅ |
| (300, 1000, 400) r=500, 축 비정렬 | 0 | ✅ |
| (503, 1000, 0) 바깥 3mm | 3 | ✅ |
| (497, 1000, 0) 안쪽 3mm | 3 (unsigned) | ✅ |
| (503, 2004, 0) dr=3, dy=4 | 5 | ✅ |
| (505, −12, 0) dr=5, dy=12 | 13 | ✅ |
| (0, 2100, 0) 끝단 위 | √(500²+100²) ≈ 509.902 | ✅ |
| (0, 1000, 0) 축 위 | 500 | ✅ |

마지막에서 두 번째가 **cap 제외 정의**를 고정한다. 평면 뚜껑까지 재면 100mm 가 나오는데,
측면 기준이므로 약 509.9mm 가 맞다.

**공차 경계 (T04)** — T=5, warn=4

| 편차 | 기대 | 결과 |
|---|---|---|
| 3.9999999 | Pass | ✅ |
| 4.0 | NearLimit | ✅ |
| 5.0 | NearLimit (**합격**) | ✅ |
| 5.0000001 | Fail | ✅ |
| `WarnThreshold` | 4.0 | ✅ |

**통계 (T05)** — 손계산 5점, 거리 0 / 2 / 4 / 5 / 5

| 항목 | 기대 | 결과 |
|---|---|---|
| Count | 5 | ✅ |
| Mean | 3.2 | ✅ |
| Max | 5.0 | ✅ |
| Pass / Near / Fail | 2 / 3 / 0 | ✅ |

**순차 == 병렬, 비트 단위 (T07)**

| 점 개수 | 거리 비트 불일치 | 통계(mean·max·개수) 일치 |
|---|---|---|
| 1 | 0 | ✅ |
| 2 | 0 | ✅ |
| 999 | 0 | ✅ |
| 10,000 | 0 | ✅ |
| 100,000 | 0 | ✅ |

`BitConverter.DoubleToInt64Bits` 비교. 허용오차 없음.

**생성기 ↔ 분석기 교차 검증** (20,000점)

| 항목 | 결과 |
|---|---|
| 계산 거리 == \|RadialOffset\| | ✅ 최대 오차 `1.705e-13` mm |
| `OutOfTolerance` 3,000점 전부 Fail | ✅ 미분류 0건 |
| Pass + Near + Fail == 전체 | ✅ |

실제 집계값: `mean=2.820mm max=12.999mm pass=14,000 near=3,000 fail=3,000 (15.00%)`
→ 생성기가 심은 **70 / 15 / 15** 비율을 분석기가 그대로 되찾았다.

**재분류**

| 항목 | 결과 |
|---|---|
| 거리 배열을 공유한다 (재계산 없음) | ✅ `ReferenceEquals` 참 |
| 공차 완화 → Fail 감소 또는 동일 | ✅ |
| 공차 강화(1mm) → Fail 증가 | ✅ |

**입력 검증**

| 입력 | 결과 |
|---|---|
| `null` 배열 | ✅ 예외 |
| 빈 배열 | ✅ 예외 |
| `NaN` 좌표 | ✅ 예외 |
| 반지름 0 | ✅ 예외 |
| 공차 0 | ✅ 예외 |
| `warnFactor` > 1 | ✅ 예외 |
| `surface` null | ✅ 예외 |

---

## 2. Unity EditMode NUnit 실행

✅ **실행 완료.** Editor 종료 후 배치모드 러너로 돌렸다.

| 항목 | 값 |
|---|---|
| 실행 일시 | 2026-12-06 01:51 UTC |
| Unity | 6000.3.30f1 (6.3 LTS) |
| 명령 | `-batchmode -nographics -runTests -testPlatform EditMode` |
| 프로세스 종료 코드 | `0` |
| 컴파일 | **오류 0, 경고 0** (`error CS`/`warning CS` 로그 전무) |
| 테스트 | **80 / 80 PASS**, failed 0, skipped 0, inconclusive 0 |
| 소요 | 0.82초 |
| 원본 결과 | [`editmode-results-step03.xml`](editmode-results-step03.xml) |

### 테스트 클래스별

| 클래스 | 통과 | 실패 | 다루는 것 |
|---|---|---|---|
| `CylinderDistanceTests` | 20 | 0 | T01–T03 거리, cap 제외, 음수 없음, 치수 검증 |
| `ToleranceTests` | 19 | 0 | T04 공차 경계, `0.8T`, `warnFactor` 검증 |
| `DeviationAnalyzerTests` | 22 | 0 | T05 통계, **T07 비트 단위 동등성**, 재분류, 입력 검증 |
| `ScanPointGeneratorTests` | 17 | 0 | STEP 02 생성기 (시드 결정성, 구간 분배) — 회귀 확인 |
| `CoreAssemblyWiringTests` | 2 | 0 | Core 가 엔진을 참조하지 않는지 |
| **합계** | **80** | **0** | |

STEP 02 의 19건 전부 그대로 통과했다 — STEP 03 변경이 기존 동작을 깨지 않았다.

### 이 실행이 추가로 증명한 것

선검증(1절)으로는 알 수 없던 것들이다.

| 항목 | 결과 |
|---|---|
| `ScanInspect3D.Runtime.dll` 빌드 | ✅ 25,600 바이트 — `AnalysisController`, `AnalysisHud` 가 **처음으로 컴파일됐다** |
| `ScanInspect3D.Core.dll` 빌드 | ✅ 17,920 바이트 |
| `ScanInspect3D.Tests.EditMode.dll` 빌드 | ✅ 24,576 바이트 |
| asmdef 참조 그래프 (Tests→Core, Runtime→Core) | ✅ 성립 |
| Core 의 엔진 비참조 (`noEngineReferences`) | ✅ 리플렉션 검사 통과 |

Runtime 이 빌드됐다는 것은 3절에서 고친 `float` 직렬화, `PointsRegenerated` 구독,
`WarnThreshold` 참조가 **실제로 컴파일되는 코드**라는 뜻이다.

### 아직 증명되지 않은 것

EditMode 테스트는 **Play 모드를 실행하지 않는다.** 따라서 다음은 여전히 미검증이며,
MT-03 을 손으로 해봐야 확인된다.

- `Task.Run` 후 `await` 가 실제로 Unity 메인 스레드로 복귀하는지
- `mesh.colors32` 업로드가 화면에 반영되는지
- HUD 가 그려지는지, Inspector 참조가 올바르게 연결됐는지
- 점군 재생성 시 결과 무효화가 실제로 동작하는지

"컴파일된다"와 "동작한다"는 다르다. 전자만 통과로 적는다.

## 3. 코드 리뷰에서 수정한 Runtime 문제

Unity 컴파일 전에 코드를 다시 읽어 세 가지를 고쳤다. 기록해둔다.

| 문제 | 증상 | 수정 |
|---|---|---|
| `[Min]`/`[Range]` 를 `double` 필드에 붙였다 | Unity 문서는 두 속성을 `float`·`int` 전용으로 명시한다. `double` 에서의 동작은 **문서화되어 있지 않다** | 직렬화 필드를 `float` 로 바꾸고 Core 호출 시 한 번만 `double` 로 올린다 — 문서화된 동작 범위 안에 머무르기 위해 |
| 점군 재생성 후 이전 결과가 남았다 | `1`/`2`/`3` 으로 점 개수를 바꾸면 HUD 가 옛 통계를 표시하고, 재분류가 길이 불일치 색상 배열을 만든다 | `ScanSceneController.PointsRegenerated` 를 구독해 `LastResult` 를 무효화 |
| HUD 가 `0.8` 을 하드코딩했다 | `warnFactor` 를 Inspector 에서 바꾸면 화면 표시와 실제 판정이 어긋난다 | `CurrentTolerance.WarnThreshold` 를 읽는다 |

세 번째는 **화면이 거짓을 말하는** 종류의 버그라서 특히 고쳐야 했다.

### 첫 번째 항목에 대한 정정

처음 이 표를 쓸 때 "Inspector 에 슬라이더가 그려지지 않는다"고 적었다. **그건 측정한 사실이
아니라 추측이었다.** Unity 는 `double` 을 `SerializedPropertyType.Float` 로 다루므로
기본 드로어가 `floatValue` 를 통해 동작할 가능성이 있고, 나는 Inspector 를 직접 보지 않았다.

정확히 말할 수 있는 것은 이것뿐이다:

- Unity 문서는 `MinAttribute`·`RangeAttribute` 를 **`float` 과 `int` 에 대해서만** 정의한다
- `double` 필드에서의 렌더링 동작은 **내가 확인하지 않았다**
- `float` 로 바꾼 것은 문서화된 범위 안에 머무르기 위한 선택이며, 공차(mm)에서 `float`
  정밀도(상대오차 약 `1e-7`)는 충분하다

실제 Inspector 렌더링은 MT-03 E-4 에서 확인했다. 결과는 **"이상 없음"** 이었으나
슬라이더인지 숫자 입력칸인지는 보고되지 않았다. 추정해서 적지 않는다
([MT-03 결과](MT-03-result.md) E-4).

> 면접에서 이 얘기를 할 때는 "문서가 float/int 만 정의한다"까지만 말하고,
> "슬라이더가 안 그려진다"고는 말하지 않는다. 확인하지 않은 것이다.

같은 패턴이 `ScanSceneController` 의 `radiusMm`·`lengthMm`(`double` + `[Min]`)에도 남아 있다.
직렬화 자체는 정상 동작한다 — 씬 파일에 `radiusMm: 500` 이 제대로 기록되어 있다.
STEP 04 범위를 늘리지 않기 위해 지금은 그대로 두고, MT-03 관찰 결과를 보고 판단한다.

---

## 4. 아직 측정하지 않은 것

- 순차 대비 병렬의 **속도 비율** — STEP 04 에서 워밍업 + 5회 이상 반복의 중앙값으로 측정
- 거리 계산과 집계의 시간 비율
- HUD 의 `Core compute` 는 `Task.Run` 디스패치 오버헤드를 포함한다. 성능표에 쓰지 않는다
