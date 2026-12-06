# STEP 04 자동 검증 결과

| 항목 | 값 |
|---|---|
| 실행 일시 | 2026-12-06 |
| Unity | 6000.3.30f1 (6.3 LTS) |
| 컴파일 | **오류 0, 경고 0** |
| EditMode | **81 / 81 PASS** — [`editmode-results-step04.xml`](editmode-results-step04.xml) |
| PlayMode | **16 / 16 PASS** — [`playmode-results-step04.xml`](playmode-results-step04.xml) |
| 성능 측정 | 완료 — [`benchmark-results.md`](benchmark-results.md) |

EditMode 는 STEP 03 의 80건에 계획서 8.1 **T05 원문 케이스**를 더해 81건이 됐다.
PlayMode 는 STEP 03 의 15건에 `RuntimeOverheadTests` 를 더해 16건이다.

---

## 1. 계획서 8.1 테스트 케이스 대응

| TC | 계획서 명세 | 대응 테스트 | 상태 |
|---|---|---|---|
| T01 | 반지름 R, 축 범위 내부 → 0mm | `PointOnSurface_HasZeroDeviation` (4 케이스) | ✅ |
| T02 | R+3mm 및 R−3mm → 각각 3mm | `RadialOffsetOnly_EqualsAbsoluteOffset`, `InsideAndOutside_SameMagnitude_GiveSameDistance` | ✅ |
| T03 | R+3mm, 축 끝단 바깥 4mm → 5mm | `RadialAndAxialOffset_CombineByPythagoras` (3-4-5, 5-12-13) | ✅ |
| T04 | 3.99 / 4 / 4.99 / 5 / 5.01mm 판정 | `Classify_RespectsBoundaries` (9 케이스) | ✅ |
| T05 | 편차 [0,3,9]mm, T=5 → 평균 4, 최대 9, 초과 1 | `Statistics_MatchPlanSpecifiedCase_T05` | ✅ |
| T06 | 동일 Seed → 동일 점군, 3구간 존재 | `SameSeed_ProducesIdenticalPoints` 외 | ✅ |
| T07 | 순차/병렬 비트 일치 | `SequentialAndParallel_ProduceBitIdenticalDistances` (1·2·999·1만·10만 점) | ✅ |
| T08 | 빈 입력, NaN/Infinity, 잘못된 반지름 | `Analyze_WithEmptyArray_Throws` 외 | ✅ |

T05 는 원래 다른 수치로 구현돼 있었다. 계획서 문구를 그대로 옮긴 케이스를 STEP 04 에서 추가했다.

---

## 2. 성능 측정 (계획서 8.2)

측정 방법과 전체 수치는 [`benchmark-results.md`](benchmark-results.md) 에 **자동 생성**된다.
여기에는 계획서 요구사항 충족 여부만 적는다.

| 계획서 요구 | 충족 | 방법 |
|---|:---:|---|
| 동일 Seed, 동일 배열, 동일 거리 함수 | ✅ | 점군을 1회만 생성해 두 모드가 같은 배열을 공유 |
| 각 모드 워밍업 | ✅ | 2회, 측정에서 제외 |
| 5회 이상 반복, 중앙값 | ✅ | 7회 (홀수라 중앙값이 실제 표본값) |
| Core 분석 구간만 Stopwatch | ✅ | `Analyze` 호출만 감쌈 |
| 생성·스케줄링·렌더링 별도 측정 | ✅ | 생성은 벤치마크에서 따로, 디스패치·Mesh 는 `RuntimeOverheadTests` 에서 |
| Speedup = 순차 중앙값 ÷ 병렬 중앙값 | ✅ | 분모 0이면 "미산정" |
| 하드웨어·Unity·Editor/Player 기록 | ✅ | 보고서 상단에 자동 기록 |
| 100만 점 | ✅ | 중단 없이 완료 |
| 병렬이 느린 경우도 기록 | ✅ | 1,000점에서 **0.41×** — 그대로 적음 |
| 결과 일치 검증 | ✅ | 매 반복 비트 비교, 전 구간 일치 |

### 요약

| Point Count | Sequential (ms) | Parallel (ms) | Speedup |
|---:|---:|---:|---:|
| 1,000 | 0.0311 | 0.0761 | **0.41×** (병렬이 느림) |
| 10,000 | 0.2643 | 0.2290 | 1.15× |
| 100,000 | 2.7356 | 2.3822 | 1.15× |
| 1,000,000 | 27.5510 | 14.0543 | 1.96× |

### 추가로 분해한 것 (계획서에 없던 것)

전체 speedup 이 12코어 대비 낮은 이유를 추정하지 않고 재기 위해,
**집계 구간을 따로 측정**했다. `Reclassify` 가 거리를 재계산하지 않고 집계만 하므로
그 시간이 곧 집계 비용이다.

| Point Count | 집계 비중 | 거리 구간만의 speedup |
|---:|---:|---:|
| 1,000 | 17.4% | 0.36× |
| 10,000 | 14.8% | 1.19× |
| 100,000 | 14.5% | 1.18× |
| 1,000,000 | 13.8% | **2.31×** |

집계가 순차로 남은 데서 오는 상한은 `1/0.138 ≈ 7.2×` 인데 실제는 1.96× 다.
**병목은 집계가 아니라 거리 구간 자체**라는 뜻이다.
거리 함수가 연산 대비 메모리 이동이 많은 형태라는 설명이 수치와 일관되지만,
**메모리 대역폭을 직접 측정하지 않았으므로 확인된 사실로 적지 않는다.**

### Core 바깥 비용 (`RuntimeOverheadTests`, 10만 점, 5회 중앙값)

| 구간 | 시간 |
|---|---:|
| Core 분석 (병렬) | 1.516 ms |
| `Task.Run` 디스패치 + `await` 복귀 | 1.106 ms |
| `Color32[]` 변환 + `mesh.colors32` 업로드 | 0.353 ms |

PlayMode 1회성 측정이므로 성능표의 중앙값과 같은 지위로 쓰지 않는다.

---

## 3. 산출물

| 항목 | 상태 |
|---|---|
| `Core/Benchmark/BenchmarkRunner.cs` | 신규 |
| `Editor/BenchmarkCommand.cs` | 신규 — 메뉴 + 배치모드 진입점, 보고서 자동 생성 |
| `tools/render_benchmark_chart.py` | 신규 — 보고서를 **파싱해** 차트 생성 (수치를 손으로 적지 않는다) |
| `screenshots/04-benchmark-results.png` | 신규 |
| `README.md` | v0.1.0 기준으로 전면 재작성 |

---

## 4. 아직 하지 않은 것

| 항목 | 상태 | 비고 |
|---|---|---|
| MT-03 E절 (HUD 표시·버튼 클릭·마우스/키보드·구도 판단) | ✅ **완료** — [MT-03 결과](MT-03-result.md) | 2026-12-06, 사용자 확인 |
| `v0.1.0` 태그 | ✅ **완료** | MT-03 PASS 후 부착 |
| macOS `.app` 빌드 | ⬜ 선택 범위 | 계획서 8.4 에서 필수 아님 |
| 30초 녹화 | ⬜ 선택 범위 | 계획서 8.5 에서 선택 |
| 공간 색인(KD-Tree/Voxel) | ⬜ 선택 범위 | 계획서 8.3, 필수 기능 우선 |

태그는 계획서 8.4 의 Editor Play 수동 검증(MT-03 E절)이 끝난 뒤에 달았다.
실행하지 않은 검사를 완료 기준으로 간주하지 않기 위해서다.
