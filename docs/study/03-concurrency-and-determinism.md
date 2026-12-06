# 03 — 순차/병렬 처리와 결정성

STEP 03 에서 만든 코드를 읽기 전에 알아야 하는 것, 그리고 면접에서 "왜 그렇게 했냐"는 질문에
답하기 위해 필요한 것만 담았다. 거리 공식 자체는 [02 — 편차 거리 계산](02-deviation-distance-math.md)에 있다.

관련 코드:
- `Assets/ScanInspect3D/Core/Analysis/DeviationAnalyzer.cs` — 계산과 집계
- `Assets/ScanInspect3D/Core/Analysis/ToleranceSpec.cs` — 공차 판정
- `Assets/ScanInspect3D/Core/Analysis/AnalysisResult.cs` — 결과 보관
- `Assets/ScanInspect3D/Runtime/Controllers/AnalysisController.cs` — 스레드 경계

---

## 1. 전체 데이터 흐름

```
 ScanSceneController          AnalysisController              DeviationAnalyzer
 (점군 생성, mm)      →      스냅샷 복사 (메인 스레드)   →   거리 계산 + 집계
                                     ↓ Task.Run                      (worker)
                             await 로 메인 복귀        ←      AnalysisResult
                                     ↓
                             Color32[] 만들어
                             PointCloudRenderer.UpdateColors
```

한 문장으로: **계산은 Unity 를 모르는 곳에서, 화면 반영은 메인 스레드에서.**

---

## 2. `Parallel.For` 가 여기서 안전한 이유

```csharp
Parallel.For(0, points.Length, i => {
    distances[i] = _surface.DistanceTo(points[i]);
});
```

병렬 코드가 깨지는 전형적인 원인은 **여러 스레드가 같은 메모리에 쓰는 것**이다.
이 루프는 그렇지 않다.

| 조건 | 이 코드에서 | 왜 중요한가 |
|---|---|---|
| 쓰기 대상이 겹치지 않는가 | `distances[i]` — 인덱스 `i` 는 스레드마다 다르다 | 겹치면 값이 유실된다 |
| 읽기 대상이 변하지 않는가 | `points` 는 스냅샷, 루프 중 아무도 쓰지 않는다 | 읽는 중에 바뀌면 결과가 비결정적이다 |
| 호출되는 함수가 상태를 갖는가 | `DistanceTo` 는 `Radius`/`Length` 만 읽는 순수 함수 | 내부 캐시가 있으면 경쟁 상태가 된다 |

`IDesignSurface` 를 **상태 없는 인터페이스로 못박은 것이 이 세 번째 조건**이다.
나중에 "구면 설계면"을 추가해도 같은 보장이 유지된다.

> 면접 대비 한 줄: "출력 인덱스가 서로 겹치지 않고 입력이 불변이며 거리 함수가 순수해서,
> 락 없이 `Parallel.For` 로 나눌 수 있었습니다."

---

## 3. 집계는 왜 병렬로 하지 않았는가

평균을 구하려면 전부 더해야 한다. 이건 **본질적으로 공유 상태**다.

```csharp
sum += d;   // 여러 스레드가 동시에 하면 값이 깨진다
```

`Interlocked.Add` 는 double 에 없고, 락을 걸면 병렬의 이득이 사라진다.
스레드별 부분합을 만들어 합치는 방법은 가능하지만 — **그러면 결과가 달라진다.**

### 부동소수점 덧셈은 결합법칙을 만족하지 않는다

```
(0.1 + 0.2) + 0.3 = 0.6000000000000001
0.1 + (0.2 + 0.3) = 0.6
```

둘 다 "맞는" 값이지만 비트가 다르다. 부분합을 만들면 **스레드가 몇 개 붙었는지에 따라
평균의 마지막 자리가 흔들린다.** 그러면 "순차와 병렬이 같은 결과를 낸다"를 증명할 수 없다.

그래서 이 프로젝트는 이렇게 했다:

- **거리 계산**: 병렬 (점마다 독립, 쓰기 인덱스 분리)
- **집계(합/최대/분류)**: 두 모드 모두 인덱스 0부터 순차

덧셈 순서가 고정되므로 평균까지 **비트 단위로 동일**하다.
그 덕분에 테스트에서 허용오차(epsilon) 없이 비교할 수 있다:

```csharp
Assert.That(BitConverter.DoubleToInt64Bits(par.Distances[i]),
            Is.EqualTo(BitConverter.DoubleToInt64Bits(seq.Distances[i])));
```

`BitConverter.DoubleToInt64Bits` 는 double 8바이트를 그대로 long 으로 본다.
`==` 보다 엄격하다 — `NaN == NaN` 은 false 지만 비트 비교는 같다고 판정하고,
`+0.0 == -0.0` 은 true 지만 비트는 다르다.

> 면접 대비 한 줄: "집계를 병렬화하면 부동소수점 덧셈 순서가 스레드 수에 따라 달라져
> 순차 결과와 비트 단위로 같다고 보장할 수 없습니다. 측정 대상인 거리 계산만 병렬화하고
> 집계는 두 모드 모두 순차로 두어, 모드 간 차이가 성능 외에는 없도록 고정했습니다."

**이 선택의 비용도 알고 있어야 한다**: 점 수가 더 커지면 순차 집계가 병목이 된다.
현재 규모(10만 점)에서는 집계가 거리 계산보다 훨씬 싸므로 문제가 아니다. STEP 04 에서
실제 비율을 측정한다.

---

## 4. 스레드 경계 — Unity API 는 메인 스레드 전용

Unity 의 거의 모든 API(`mesh.colors32`, `transform`, `Debug.Log` 일부)는
**메인 스레드에서만** 호출할 수 있다. worker 에서 부르면 예외가 나거나 에디터가 죽는다.

이 프로젝트는 그 규칙을 주의력에 맡기지 않았다:

```json
// Core/ScanInspect3D.Core.asmdef
"noEngineReferences": true
```

Core 어셈블리는 `UnityEngine` 을 **참조조차 할 수 없다.** 그래서 worker 에서 도는 코드는
실수로도 Unity API 를 부를 수 없다 — 컴파일이 안 된다.

> 면접 대비 한 줄: "스레드 안전을 코딩 규칙이 아니라 어셈블리 경계로 강제했습니다.
> Core 는 asmdef 에서 엔진 참조를 끊어두어, worker 스레드에서 Unity API 를 호출하는
> 코드는 애초에 컴파일되지 않습니다."

### `await` 가 메인 스레드로 돌아오는 이유

```csharp
var result = await Task.Run(() => analyzer.Analyze(...));
// ← 여기는 다시 메인 스레드
```

`await` 는 "원래 있던 컨텍스트로 돌아간다". Unity 는 메인 스레드에
`SynchronizationContext` 를 설치해두므로, 메인 스레드에서 시작한 `await` 는
메인 스레드로 복귀한다. 그래서 복귀 직후에 Unity API 를 불러도 된다.

다만 그걸 **믿고 끝내지 않고 실제로 확인한다**:

```csharp
if (Thread.CurrentThread.ManagedThreadId != _mainThreadId) { /* 중단 */ }
```

전제가 깨지면 조용히 잘못 동작하는 대신 에러를 남기고 멈춘다.

### 스냅샷을 복사하는 이유

worker 가 도는 동안 사용자가 `1`/`2`/`3` 을 눌러 점군을 다시 생성할 수 있다.
그러면 분석 입력이 도중에 바뀐다. 그래서 `Run()` 은 메인 스레드에서 `Point3D[]` 복사본을
만들어 넘긴다. 복사 비용(10만 점 × 24바이트 ≈ 2.4MB)이 비결정적 결과보다 싸다.

같은 이유로 점군이 재생성되면 이전 결과를 버린다
(`ScanSceneController.PointsRegenerated` → `LastResult = null`).
안 버리면 HUD 가 옛 통계를 보여주고, 길이가 다른 색상 배열을 만들게 된다.

---

## 5. 왜 거리 배열을 결과에 들고 있는가

`AnalysisResult` 는 `double[] Distances` 를 그대로 보관한다. 10만 점이면 800KB다.
그래도 들고 있는 이유:

**공차를 바꾸는 것은 거리를 바꾸지 않는다.** 공차 5mm → 3mm 로 바꿀 때 필요한 것은
재분류뿐이고, 거리 재계산은 낭비다.

```csharp
public AnalysisResult Reclassify(AnalysisResult source, ToleranceSpec tolerance)
    => Aggregate(source.Distances, tolerance, source.Mode);   // 같은 배열 재사용
```

STEP 02 에서 좌표와 색상을 분리해둔 것(`UpdateColors`)이 여기서 값을 한다:
공차를 바꿀 때 Mesh 의 정점 위치를 다시 올리지 않고 색상 배열만 교체한다.

| 바뀐 것 | 다시 해야 하는 일 | 다시 하지 않아도 되는 일 |
|---|---|---|
| 카메라 | 없음 (GPU 가 매 프레임 변환) | 전부 |
| 공차 | 분류, 색상 업로드 | 점 생성, 거리 계산, 좌표 업로드 |
| 점 개수 | 전부 | — |

---

## 6. 입력 검증에서 내린 결정

| 입력 | 처리 | 이유 |
|---|---|---|
| `null` 배열 | `ArgumentNullException` | 호출 측 버그다 |
| **빈 배열** | **`ArgumentException`** | 평균이 `0/0 = NaN`. "0점인데 합격"은 무의미한 결과다 |
| `NaN`/`Infinity` 좌표 | `ArgumentException` | 거리도 `NaN` 이 되고, `NaN > T` 가 false 라서 **조용히 Pass 로 분류된다** |
| 공차 ≤ 0 또는 비유한 | `ArgumentException` | 모든 점이 Fail 이 되는 무의미한 규격 |

세 번째 줄이 가장 중요하다. `NaN` 과의 모든 비교는 false 이므로,
검증 없이 통과시키면 **잘못된 점이 합격으로 보고된다.** 검사에서 가장 나쁜 실패 방향이다.

---

## 7. 공차 판정 경계 — `>` 와 `>=` 를 혼동하지 않기

```csharp
if (deviation > Value)         return DeviationClass.Fail;       // 초과만 불합격
if (deviation >= WarnThreshold) return DeviationClass.NearLimit;  // 0.8T 이상 경고
return DeviationClass.Pass;
```

- 편차가 **정확히 T** 인 점은 **합격**이다 (`>` 이므로). 계획서가 명시한 규칙이다.
- **NearLimit 는 시각적 경고일 뿐 불합격이 아니다.** 주황색은 "곧 넘을 수 있다"는 표시이고,
  합격/불합격 기준을 바꾸지 않는다.
- `0.8` 은 상수가 아니라 `warnFactor` 로 조정 가능하다. HUD 도 하드코딩된 0.8 을 쓰지 않고
  `WarnThreshold` 를 읽는다.

테스트는 경계를 **양쪽에서** 찌른다: `3.9999999 → Pass`, `4.0 → NearLimit`,
`5.0 → NearLimit`, `5.0000001 → Fail`.

---

## 8. 생성기와 분석기를 교차 검증한 방법

이게 이 단계에서 가장 유용한 테스트다.

점군 생성기는 극좌표로 점을 만든다: `r = R + offset` 위치에 놓고 `offset` 을
`ScanPoint.RadialOffset` 에 기록한다. 축 범위 안이라면 **참값 편차는 정확히 `|offset|`** 이다.

분석기는 그걸 전혀 모른 채 직교좌표에서 거리를 계산한다.

```csharp
double computed = analyzer.Surface.DistanceTo(p.Position);
Assert.That(computed, Is.EqualTo(Math.Abs(p.RadialOffset)).Within(1e-9));
```

**서로 독립적인 두 경로가 같은 값을 내야 한다.** 한쪽에 부호 오류나 좌표축 혼동이 있으면
여기서 걸린다. 실측 최대 오차는 `1.7e-13` mm 로, double 정밀도 한계 수준이었다.

> 면접 대비 한 줄: "생성기가 설계 오프셋을 알고 점을 심고, 분석기는 좌표만 보고 거리를
> 계산합니다. 두 경로가 독립적이라서, 일치하면 양쪽이 동시에 같은 방식으로 틀렸을 때만
> 통과합니다."

---

## 9. 이번 단계에서 아직 측정하지 않은 것

정직하게 적어둔다. **STEP 04 까지는 성능에 대해 아무 주장도 하지 않는다.**

- 병렬이 순차보다 **몇 배** 빠른지 — 측정 전이다
- 거리 계산과 집계의 **시간 비율** — 측정 전이다
- HUD 에 표시되는 `Core compute` 는 `Task.Run` 디스패치 오버헤드를 **포함한다**.
  STEP 04 의 벤치마크는 워밍업 후 반복 측정의 중앙값을 쓰며, 이 숫자와 다를 수 있다.

HUD 숫자는 "동작 확인용"이고, 성능표에 들어갈 숫자는 별도로 측정한다.
