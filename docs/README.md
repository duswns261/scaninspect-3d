# ScanInspect 3D — 문서 인덱스

문서를 네 종류로 나눈다. **읽는 것 / 직접 손으로 해보는 것 / 결과를 적는 것 / 계획**이다.
이 중 `plan/` 은 저장소에 올리지 않는다.

| 폴더 | 성격 | 언제 쓰는가 |
|---|---|---|
| [`study/`](study/) | **읽어야 하는 것.** 개념 해설, 코드 해설, 수식 유도 | 작업 전 예습, 면접 전 복습 |
| [`manual-tests/`](manual-tests/) | **손으로 직접 해야 하는 것.** Unity Editor 조작 절차와 판정 체크리스트 | Editor 앞에 앉았을 때 |
| [`records/`](records/) | **실제 결과를 적는 것.** 실행한 것만, 실행한 그대로 | 테스트/측정 직후 |
| `plan/` | 계획서와 의사결정 기록 — **저장소에 포함하지 않는다** (로컬 전용) | 범위가 흔들릴 때 |

`study/`는 읽고 이해하는 용도, `manual-tests/`는 Unity 앞에서 따라 하는 용도다.
두 개가 섞이면 작업 중에 긴 설명을 읽게 되므로 일부러 분리했다.

## 읽어야 하는 것 (study)

| 문서 | 다루는 내용 | 관련 단계 |
|---|---|---|
| [01 — Mesh와 점군 렌더링](study/01-mesh-and-point-rendering.md) | GameObject/Component, Mesh = 배열 2개, Points vs Quad, Vertex Color, Index Buffer, bounds, Shader | STEP 01–02 |
| [02 — 편차 거리 계산](study/02-deviation-distance-math.md) | 유한 원통 측면까지의 거리 유도, 공차 판정, 단위, 손계산 예제 | STEP 02–03 |
| [03 — 순차/병렬 처리와 결정성](study/03-concurrency-and-determinism.md) | Parallel.For 안전 조건, 부동소수점 결합법칙, 스레드 경계, 비트 단위 동등성, 교차 검증 | STEP 03 |

설치 오차 추정(강체 변환, 최소자승 정규방정식, trimmed least squares, gauge freedom)은
별도 study 문서 없이 [README §2·§6.2](../README.md) 와
[`AlignmentEstimator`](../Assets/ScanInspect3D/Core/Analysis/AlignmentEstimator.cs) 의
주석에 적혀 있다.

측정 방법론(워밍업·중앙값·구간 분해)은 [`records/benchmark-results.md`](records/benchmark-results.md)
상단과 [`records/step-04-automated.md`](records/step-04-automated.md) §2 에 적혀 있다.

## 손으로 해야 하는 것 (manual-tests)

| 문서 | 내용 | 상태 |
|---|---|---|
| [MT-01 — 점 렌더링 스모크 테스트](manual-tests/MT-01-point-render-smoke-test.md) | 100점 Metal 가시성 판정, Points/Quad 결정 | ✅ **PASS** |
| [MT-02 — 설계 원통 + 점군 + 카메라](manual-tests/MT-02-design-cylinder-and-point-cloud.md) | 원통 Transform, 3구간 점군, 카메라 조작, 10만 점 | ✅ **PASS** |
| [MT-03 — 편차 분석 + 공차 판정](manual-tests/MT-03-deviation-analysis.md) | 대부분 자동화됨. A절·E절은 사람이 수행 | ✅ **PASS** |
| [MT-04 — 시연 리허설 및 사람 눈 확인](manual-tests/MT-04-demo-rehearsal.md) | HUD 가독성·구도·조작 안정성. **자동 테스트가 증명할 수 없는 것만** | ✅ **PASS** |

## 결과 기록 (records)

| 문서 | 내용 |
|---|---|
| [환경 점검](records/environment.md) | 실제 확인한 Mac/Unity/도구 버전, 미검증 항목 |
| [STEP 01 자동 검증 결과](records/step-01-automated.md) | ✅ 컴파일 0 오류, EditMode 2/2 PASS (실제 실행) |
| [MT-01 결과](records/MT-01-result.md) | ✅ Points + PSIZE 채택. Metal 점 크기 undefined 문제와 해결 |
| [STEP 02 자동 검증](records/step-02-automated.md) | ✅ 컴파일 0 오류, EditMode **19/19 PASS** |
| [MT-02 결과](records/MT-02-result.md) | ✅ 원통+점군 정합, 3구간 확인, **10만 점 달성** |
| [STEP 03 자동 검증](records/step-03-automated.md) | ✅ 컴파일 0 오류 0 경고, EditMode **80/80 PASS**, Core 선검증 34/34 |
| [STEP 03 PlayMode 통합 검증](records/step-03-playmode.md) | ✅ PlayMode **15/15 PASS**, 스크린샷 자동 캡처 + 픽셀 검증 |
| [MT-03 결과](records/MT-03-result.md) | ✅ 배선·HUD·버튼·입력 확인. 자동 16/16 + 사람 확인 |
| [STEP 04 자동 검증](records/step-04-automated.md) | ✅ EditMode **81/81**, PlayMode **16/16**, 계획서 T01~T08 대응표 |
| [STEP 05 자동 검증](records/step-05-automated.md) | ✅ EditMode **112/112**, PlayMode **36/36**. 설치 오차·정합·표시 모드·100만 점. **잡은 결함 4건** |
| [MT-04 결과](records/MT-04-result.md) | ✅ HUD·구도·조작 전체 확인, 문제 없음. **항목별이 아닌 전체 확인**임을 명시 |
| [성능 측정 결과](records/benchmark-results.md) | ✅ 1천~100만 점, 워밍업 후 7회 중앙값, 구간 분해 (자동 생성) |

## 원칙

- 실행하지 않은 것을 **통과로 기록하지 않는다.** 미검증은 미검증으로 남긴다.
- 자동 테스트(NUnit)와 수동 확인(Game View)을 **구분해서** 적는다.
- 측정하지 않은 성능 수치를 **예시로라도 결과표에 쓰지 않는다.**
