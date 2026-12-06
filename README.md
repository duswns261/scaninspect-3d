# ScanInspect 3D

설계 형상과 가상 스캔 점군(Point Cloud)의 공간적 편차를 계산하고, 공차 초과 지점을
색상으로 시각화하는 macOS용 산업 3D 검사 PoC.

**v0.1.0** · Unity 6.3 LTS (6000.3.30f1) · Built-In Render Pipeline · Apple Silicon

![편차 분석 결과](screenshots/03-deviation-analysis-100k.png)

> 10만 점 분석 결과. 초록 = 합격, 주황 = 공차 80% 이상 경고, 빨강 = 공차 초과.
> 오른쪽의 빨간 띠와 왼쪽 아래 주황 띠가 생성기가 의도적으로 심은 결함 영역이다.

---

## 1. 무엇을 하는가

1. 설계 형상(반지름 500mm, 길이 2000mm의 유한 원통)을 **수식으로** 정의한다
2. 그 표면 근처에 합성 스캔 점군을 생성한다 — 정상 70%, 경계 근접 15%, 공차 초과 15%
3. 각 점에서 설계 표면까지의 **최단 거리**를 계산한다
4. 공차(기본 5mm)로 판정하고 통계를 낸다
5. 판정 결과를 점군의 색으로 칠한다
6. 같은 계산을 **순차와 병렬로 각각 수행하고, 결과가 같은지 비트 단위로 검증**한다

6번이 이 프로젝트의 중심이다. 병렬화는 속도를 위한 것이지만,
**다른 답을 더 빨리 내는 것은 개선이 아니다.**

## 2. 범위

| 포함 | 제외 |
|---|---|
| 수학적으로 정의된 유한 원통 **측면**까지의 거리 | 끝단 면(cap), 임의 CAD/OBJ Mesh |
| 고정 Seed 합성 점군 (3구간) | 실제 스캐너, 실제 점군 파일 로딩 |
| 공차 판정 및 통계 | ICP 정합(Registration) |
| 순차 / `Parallel.For` 처리 및 성능 비교 | DB, MQTT, AI, CAD 편집 UI |
| 점군 렌더링, 오빗 카메라, 디버그 HUD | 공간 색인(KD-Tree, Voxel), 점 선택 |

설계 모델과 가상 점군은 **이미 동일한 좌표계에 정렬되어 있다고 가정**한다.

## 3. 실행 방법

### 3.1 Editor에서 보기

1. Unity Hub에서 **6000.3.30f1**로 이 프로젝트를 연다
2. `Assets/ScanInspect3D/Scenes/InspectionScene.unity` 를 연다
3. **▶ Play**

| 조작 | 동작 |
|---|---|
| 좌측 상단 `Run Sequential` / `Run Parallel` | 분석 실행 |
| `1` / `2` / `3` | 점 개수 1,000 / 10,000 / 100,000 |
| `C` | 설계 원통 표시 토글 |
| 우클릭 드래그 (또는 Alt+좌클릭) | 회전 |
| 스크롤 | 확대/축소 |
| Shift+드래그 (또는 휠 드래그) | 이동 |
| `R` / `F` | 카메라 리셋 / 전체 맞춤 |

### 3.2 테스트 실행 (Unity 없이 화면 조작 없이)

```bash
UNITY=/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity

# EditMode — Core 로직
"$UNITY" -batchmode -nographics -projectPath . -runTests \
         -testPlatform EditMode -testResults results-edit.xml

# PlayMode — 씬 통합, Mesh 색상, 스크린샷 자동 캡처 (-nographics 를 빼야 Metal 이 올라온다)
"$UNITY" -batchmode -projectPath . -runTests \
         -testPlatform PlayMode -testResults results-play.xml
```

Editor를 띄워 둔 채로는 프로젝트가 잠겨 실행되지 않는다. 먼저 종료해야 한다.

### 3.3 성능 측정 재실행

```bash
"$UNITY" -batchmode -nographics -projectPath . \
         -executeMethod ScanInspect3D.EditorTools.BenchmarkCommand.RunFromCommandLine

python3 tools/render_benchmark_chart.py   # 결과표를 읽어 차트 이미지 재생성
```

결과는 [`docs/records/benchmark-results.md`](docs/records/benchmark-results.md)에 **자동 생성**된다.
Editor 메뉴 `ScanInspect3D/성능 측정 실행` 으로도 같은 일을 한다.

## 4. 구조

```
Assets/ScanInspect3D/
├── Core/        # 순수 C#. UnityEngine 참조 없음. 단위 mm, double
│   ├── Models/      Point3D, ScanPoint
│   ├── Geometry/    IDesignSurface, CylinderSurface
│   ├── Sampling/    DeterministicRandom, ScanPointGenerator
│   ├── Analysis/    ToleranceSpec, DeviationAnalyzer, AnalysisResult
│   └── Benchmark/   BenchmarkRunner, BenchmarkCase
├── Runtime/     # Unity API 담당. 단위 m, float. mm→m 변환은 여기 한 곳에서만
│   ├── Rendering/   PointCloudRenderer, DesignCylinderView
│   ├── Camera/      OrbitCameraController
│   ├── Controllers/ ScanSceneController, AnalysisController
│   └── UI/          AnalysisHud
├── Editor/      # BenchmarkCommand (메뉴 + 배치모드 진입점)
└── Tests/       # EditMode 81건, PlayMode 16건
```

### Core가 엔진을 참조하지 않는다는 것의 의미

```json
// Core/ScanInspect3D.Core.asmdef
"noEngineReferences": true
```

이건 스타일 선언이 아니라 **기계적 강제**다. Core 코드에서 `UnityEngine` 을 쓰면
컴파일이 실패한다. 그래서:

- Core는 Unity 없이도 단독 컴파일·실행된다 (실제로 개발 중에 Mono로 선검증했다)
- **worker 스레드에서 Unity API를 호출하는 코드를 실수로도 작성할 수 없다.**
  Unity API는 메인 스레드 전용인데, 그 규칙을 주의력이 아니라 어셈블리 경계로 지켰다

`CoreAssemblyWiringTests` 가 리플렉션으로 이 성질을 테스트로 고정한다.

## 5. 알고리즘

### 5.1 유한 원통 측면까지의 거리

축은 Y, 축 범위는 `[0, L]`. 점 `(x, y, z)` 에서:

```
r  = √(x² + z²)                    반지름 방향 거리
dr = r − R                          표면에서 반지름 방향으로 벗어난 양
dy = max(0, −y, y − L)              축 범위를 벗어난 양 (안쪽이면 0)
d  = √(dr² + dy²)
```

- **부호 없는 거리**다. 안쪽으로 3mm와 바깥쪽으로 3mm가 모두 3mm로 나온다
- **끝단 면(cap)은 정의에서 제외**했다. 축 범위 밖의 점은 측면의 모서리(rim)까지 잰다.
  예: `(0, 2100, 0)` 은 cap 기준이면 100mm지만, 측면 기준이라 `√(500²+100²) ≈ 509.9mm` 다
- 축 범위 안이면 `dy = 0` 이므로 `d = |dr|` 로 단순해진다

유도 과정과 손계산 예제 10개는
[`docs/study/02-deviation-distance-math.md`](docs/study/02-deviation-distance-math.md) 에 있다.

> **화면의 원통은 삼각형 근사이고, 계산은 수식이 기준이다.**
> Unity 기본 Cylinder는 20각형 근사라 최대 `R(1−cos(π/20)) ≈ 6.16mm` 의 오차가 있다.
> 공차 5mm보다 크다. 그래서 판정에는 메시를 쓰지 않는다.

### 5.2 공차 판정

```csharp
if (deviation > Value)          return Fail;       // 초과만 불합격
if (deviation >= WarnThreshold) return NearLimit;  // 0.8T 이상 경고 (합격)
return Pass;
```

- 편차가 **정확히 T인 점은 합격**이다 (`>` 이므로)
- **NearLimit는 시각적 경고일 뿐 불합격이 아니다.** 합격 기준을 바꾸지 않는다

### 5.3 순차 / 병렬

거리 계산만 병렬화하고, **집계는 두 모드 모두 순차로** 수행한다.

```csharp
// 병렬: 출력 인덱스가 겹치지 않고 입력이 불변이며 DistanceTo 가 순수 함수라 락이 필요 없다
Parallel.For(0, points.Length, i => { distances[i] = _surface.DistanceTo(points[i]); });

// 집계: 인덱스 0부터 순서대로. 두 모드 공통 경로
for (int i = 0; i < distances.Length; i++) { sum += distances[i]; ... }
```

**집계를 병렬화하지 않은 이유**는 부동소수점 덧셈이 결합법칙을 만족하지 않기 때문이다.

```
(0.1 + 0.2) + 0.3 = 0.6000000000000001
0.1 + (0.2 + 0.3) = 0.6
```

스레드별 부분합을 합치면 **스레드가 몇 개 붙었는지에 따라 평균의 마지막 자리가 흔들린다.**
그러면 "순차와 병렬이 같은 결과를 낸다"를 비트 단위로 증명할 수 없다.
덧셈 순서를 고정한 덕분에 테스트에서 허용오차 없이 비교한다.

자세한 설명은
[`docs/study/03-concurrency-and-determinism.md`](docs/study/03-concurrency-and-determinism.md).

### 5.4 단위

| 영역 | 단위 | 타입 |
|---|---|---|
| Core | **mm** | `double` |
| Unity Runtime | **m** (1 unit = 1 m) | `float` |

변환은 `ScanSceneController` 한 곳에서만 일어난다. 경계를 하나로 묶어두면
"이 숫자가 mm인가 m인가"를 코드 어디서도 다시 묻지 않아도 된다.

## 6. 테스트 결과 (실측)

| 종류 | 결과 | 원본 |
|---|---|---|
| 컴파일 | 오류 0, 경고 0 | — |
| **EditMode (NUnit)** | **81 / 81 PASS** | [`editmode-results-step04.xml`](docs/records/editmode-results-step04.xml) |
| **PlayMode (NUnit)** | **16 / 16 PASS** | [`playmode-results-step04.xml`](docs/records/playmode-results-step04.xml) |

| 테스트 클래스 | 건수 | 다루는 것 |
|---|---:|---|
| `CylinderDistanceTests` | 20 | 거리 공식, cap 제외, 치수 검증 |
| `ToleranceTests` | 19 | 공차 경계값 (`3.9999999`/`4.0`/`5.0`/`5.0000001`) |
| `DeviationAnalyzerTests` | 23 | 통계, **순차/병렬 비트 동등성**, 재분류, 입력 검증 |
| `ScanPointGeneratorTests` | 17 | 시드 결정성, 3구간 분배 |
| `CoreAssemblyWiringTests` | 2 | Core의 엔진 비참조 |
| `InspectionSceneIntegrationTests` | 14 | 씬 배선, Mesh 색상 반영, 메인 스레드 복귀 |
| `ScreenshotCaptureTests` | 1 | 렌더 픽셀 검증 + 캡처 |
| `RuntimeOverheadTests` | 1 | 디스패치·Mesh 업로드 비용 측정 |

### 특히 의미 있는 세 가지

**1. 생성기와 분석기의 교차 검증.** 생성기는 극좌표로 `r = R + offset` 위치에 점을 놓고
`offset` 을 기록한다. 분석기는 그걸 모른 채 직교좌표에서 거리를 계산한다.
**독립적인 두 경로가 같은 값을 내야 한다.** 실측 최대 오차 `1.7e-13` mm.

**2. 색상 인덱스 대응 전수 검사.** `mesh.colors32` 를 되읽어, 같은 판정을 받은
10만 개 점이 전부 같은 색인지 확인한다. 개수만 맞고 순서가 섞인 경우를 잡는다.

**3. Inspector 참조 배선 테스트.** `[SerializeField]` 를 리플렉션으로 읽어
`None` 인 칸이 없는지 본다. 참조가 풀리면 예외도 로그도 없이 조용히 죽기 때문에,
사람 눈보다 테스트가 낫다.

## 7. 성능 측정

![성능 측정 결과](screenshots/04-benchmark-results.png)

측정 환경: **Apple M2 Max** (12 논리 코어: 성능 8 + 효율 4), 32GB RAM,
macOS 15.7.3, Unity 6000.3.30f1 **Editor 프로세스 (Mono)**.
워밍업 2회 후 **7회 반복, 중앙값**. 점군 생성과 렌더링은 측정에서 제외.

| Point Count | Sequential (ms) | Parallel (ms) | Speedup | 결과 일치 |
|---:|---:|---:|---:|:---:|
| 1,000 | 0.0311 | 0.0761 | **0.41×** | ✅ 비트 일치 |
| 10,000 | 0.2643 | 0.2290 | 1.15× | ✅ 비트 일치 |
| 100,000 | 2.7356 | 2.3822 | 1.15× | ✅ 비트 일치 |
| 1,000,000 | 27.5510 | 14.0543 | 1.96× | ✅ 비트 일치 |

### 읽는 법

**1,000점에서 병렬이 2.4배 느리다.** 스레드 분배 비용이 계산량보다 크기 때문이다.
숨기지 않고 그대로 적는다 — 병렬화가 언제나 이득이 아니라는 것이 측정의 결론이다.

**100만 점에서도 12코어 대비 1.96배뿐이다.** 원인을 추정하지 않고 구간을 분해해 쟀다.

| Point Count | 집계 (ms, 공통·순차) | 순차 거리 (ms) | 병렬 거리 (ms) | 거리 구간 speedup | 집계 비중 |
|---:|---:|---:|---:|---:|---:|
| 1,000 | 0.0054 | 0.0257 | 0.0707 | 0.36× | 17.4% |
| 10,000 | 0.0392 | 0.2251 | 0.1898 | 1.19× | 14.8% |
| 100,000 | 0.3971 | 2.3385 | 1.9851 | 1.18× | 14.5% |
| 1,000,000 | 3.7901 | 23.7609 | 10.2642 | 2.31× | 13.8% |

집계가 순차로 남아 있으면 전체 speedup이 `1 / 집계비중 ≈ 7.2×` 로 묶이지만(암달의 법칙),
실제 값은 거기에 한참 못 미친다. **즉 병목은 집계가 아니라 거리 구간 자체**다.
거리 함수는 점당 제곱근 하나와 곱셈 몇 번인데 점당 24바이트를 읽고 8바이트를 쓴다 —
연산보다 메모리 이동이 지배적인 형태다.
다만 **메모리 대역폭을 직접 측정하지는 않았으므로, 이는 수치와 일관된 설명이지
측정으로 확인된 사실은 아니다.**

### Core 바깥의 비용 (PlayMode, 10만 점, 5회 중앙값)

| 구간 | 시간 |
|---|---:|
| Core 분석 (병렬) | 1.516 ms |
| `Task.Run` 디스패치 + `await` 복귀 왕복 | 1.106 ms |
| 판정 → `Color32[]` 변환 + `mesh.colors32` 업로드 | 0.353 ms |

10만 점 규모에서는 **디스패치 왕복이 계산 자체와 비슷하다.** 이 규모에서 병렬화의
실익이 크지 않은 이유이기도 하다.

전체 수치와 측정 산포는
[`docs/records/benchmark-results.md`](docs/records/benchmark-results.md) 에 있다.

## 8. 실행 화면

| | |
|---|---|
| ![스모크 테스트](screenshots/01-smoke-test-100-points.png) | **100점 Metal 스모크 테스트.** `MeshTopology.Points` 가 Metal에서 보이는지 먼저 확인했다 |
| ![설계 원통과 점군](screenshots/02-design-cylinder-and-point-cloud.png) | **설계 원통 + 생성된 점군.** 생성 단계의 3구간 색상 |
| ![편차 분석](screenshots/03-deviation-analysis-100k.png) | **10만 점 편차 분석 결과.** 판정 기준 색상 |
| ![성능](screenshots/04-benchmark-results.png) | **순차/병렬 측정 결과** |

> 3번 이미지는 사람이 캡처한 것이 아니라 PlayMode 테스트가 카메라를 `RenderTexture` 로
> 렌더해 저장한 것이다. 같은 테스트가 픽셀을 세어 세 판정 색이 모두 나왔는지,
> 점이 화면을 다 덮어버리지 않았는지 검증한다.

## 9. 개발 중 실제로 겪은 문제

기록해 둘 가치가 있는 것만.

**Metal에서 점 크기가 정의되지 않는다.** 첫 Play에서 100개의 점이 화면을 뒤덮는 거대한
사각형으로 그려졌다. 원인은 셰이더가 `PSIZE` 를 쓰지 않은 것이었다 — Metal은 정점
셰이더가 `[[point_size]]` 를 쓰지 않으면 **값이 정의되지 않는다.**
`float size : PSIZE;` 를 추가해 해결했다.
지금은 `ScreenshotCaptureTests` 가 화면 점유율 95% 상한을 걸어 이 회귀를 막는다.

**그 과정에서 내가 쓴 문서가 틀렸다.** 처음에 "Metal에는 `gl_PointSize` 에 해당하는
수단이 없다"고 적었는데, 측정으로 반증되어 수정했다.
([`docs/study/01`](docs/study/01-mesh-and-point-rendering.md))

**`[Min]`/`[Range]` 는 `double` 필드에 대해 문서화되어 있지 않다.** Unity 문서는 두 속성을
`float`·`int` 에 대해서만 정의한다. 직렬화 필드를 `float` 로 바꾸고 Core 호출 시
한 번만 `double` 로 올리도록 했다.

## 10. 한계와 다음 단계

> 현재 PoC는 설계 모델과 가상 스캔 점군이 동일한 좌표계에 정렬되어 있다고 가정하며,
> 수학적으로 정의된 유한 원통의 측면에 대한 편차를 계산한다. 끝단 면과 실제 스캔 파일은
> 범위 밖이다. 임의 CAD Triangle Mesh를 지원하려면 Point-to-Triangle Distance 및
> BVH/AABB Tree 등 최근접 표면 탐색 최적화가 필요하다. 설계 데이터 자체가 점군이면
> Point-to-Point Distance 및 KD-Tree/Voxel Grid를 고려할 수 있다. 실제 현장
> 데이터에서는 Registration이 선행되어야 하며, 향후 실제 점군 파일 로딩·좌표
> 정합·임의 형상 편차 분석·대용량 렌더링으로 확장할 수 있다.

### 세 가지 "최근접 거리"는 서로 다른 문제다

| 설계 데이터 | 필요한 계산 | 자료구조 |
|---|---|---|
| **수식으로 정의된 형상** (이 PoC) | 해석적 점-표면 거리 | 불필요. O(1) |
| 임의 CAD Triangle Mesh | Point-to-Triangle Distance | BVH / AABB Tree |
| 설계 자체가 점군 | Point-to-Point Distance | KD-Tree / Voxel Grid |

이 PoC가 공간 색인 없이 100만 점을 14ms에 처리하는 것은 **문제가 쉽기 때문**이지
구현이 빨라서가 아니다. 형상이 수식이라 탐색이 필요 없다.

### 검증되지 않은 것

- **빌드된 Player 성능.** 위 수치는 Editor(Mono) 기준이다. IL2CPP는 다를 수 있다
- **메모리 대역폭이 병목이라는 설명.** 수치와 일관되지만 직접 측정하지 않았다
- **서명·공증 없는 `.app` 의 타인 Mac 실행.** 빌드 자체가 선택 범위였다

## 11. 문서

| | |
|---|---|
| [`docs/README.md`](docs/README.md) | 문서 인덱스 |
| [`docs/study/`](docs/study/) | 개념 해설 — Mesh와 점군, 거리 수식, 동시성과 결정성 |
| [`docs/manual-tests/`](docs/manual-tests/) | 수동 테스트 절차 (대부분 자동화됨) |
| [`docs/records/`](docs/records/) | 실제 실행 결과만 기록 |

문서에는 **실행하지 않은 것을 통과로 적지 않는다**는 규칙을 적용했다.
자동 테스트와 수동 확인을 구분하고, 측정하지 않은 성능 수치는 예시로도 쓰지 않았다.

## 12. 라이선스 및 데이터

합성 데이터만 사용한다. 실제 기업·고객 데이터나 상용 CAD 파일은 포함되어 있지 않다.
