# STEP 02 — 자동 검증 결과 (2026-12-04)

커맨드라인(batchmode)으로 **실제 실행한** 결과. 화면 확인은 [`MT-02`](../manual-tests/MT-02-design-cylinder-and-point-cloud.md).

## 결과

```
error CS: 0건
EditMode: total=19 passed=19 failed=0 skipped=0 → Passed
```

원본: [`editmode-results-step02.xml`](editmode-results-step02.xml)

| 분류 | 테스트 | 결과 |
|---|---|---|
| 구조 | `TestAssembly_CanReference_CoreAssembly` | ✅ |
| 구조 | `CoreAssembly_DoesNotReference_UnityEngine` | ✅ |
| 재현성 | `SameSeed_ProducesIdenticalPoints` (비트 단위) | ✅ |
| 재현성 | `DifferentSeed_ProducesDifferentPoints` | ✅ |
| 구간 보장 | `Generate_ProducesAllThreeRegions` | ✅ |
| 구간 보장 | `Generate_WithThreePoints_StillCoversAllRegions` | ✅ |
| 설계값 | `RadialOffset_StaysWithinDesignedRange` × 3구간 | ✅ |
| 성질 | `GeneratedPoint_LiesAtExpectedRadius` | ✅ |
| 성질 | `GeneratedPoints_StayWithinAxialRange` | ✅ |
| 성질 | `AllGeneratedPoints_AreFinite` | ✅ |
| 입력 검증 | `Generate_WithNonPositiveCount_Throws` × 2 | ✅ |
| 입력 검증 | `CylinderSurface_WithInvalidRadius_Throws` × 4 (0, 음수, NaN, ∞) | ✅ |
| 입력 검증 | `Generator_WithImpossibleRatios_Throws` | ✅ |

## 설계 결정 기록

### 1. `System.Random` 대신 직접 구현한 결정적 난수기

.NET 문서는 `Random` 의 내부 알고리즘이 버전에 따라 바뀔 수 있다고 명시한다.
이 프로젝트의 전제는 "같은 Seed = 같은 점군"이고 그 위에 회귀 테스트와
순차/병렬 비교가 올라간다. 재현성의 기반을 런타임 구현에 맡길 수 없어
xorshift128+ 를 Core 에 직접 넣었다 (`DeterministicRandom`).
암호학적 안전성은 목표가 아니다.

### 2. 구간별 개수를 명시적으로 배분

θ·y 를 균일 추출한 뒤 결함 영역에 들어간 것만 분류하는 방식은 쓰지 않았다.
결함 영역이 측면 전체에서 차지하는 비율이 작기 때문이다.

| 영역 | 측면 대비 면적 | 1,000점 균일 추출 시 기대 표본 |
|---|---:|---:|
| 주황 (θ 30~60°, y 300~700mm) | **1.67 %** | 약 17개 |
| 빨강 (θ 180~240°, y 1200~1600mm) | **3.33 %** | 약 33개 |

"세 색상이 화면에 실제로 보여야 한다"는 요구사항을 운에 맡길 수 없으므로
70 % / 15 % / 15 % 로 배분하고, 정상 구간은 결함 영역을 재추출로 회피한다.
재추출 횟수에 상한(64회)을 두어 결정성을 유지한다.

### 3. `ScanPoint` 가 적용된 오프셋을 보관

점을 `r = Radius + offset` 에 놓으므로 축 범위 안에서는
**설계 표면까지의 거리가 정확히 `|offset|`** 이다. 즉 기댓값을 미리 아는 데이터다.
테스트 `GeneratedPoint_LiesAtExpectedRadius` 가 이 성질을 고정하고 있으며,
STEP 03 의 거리 계산을 이 값으로 검증할 수 있다.

### 4. 색상의 출처 — 현재는 "생성 구간"

STEP 02 의 점 색상은 `ScanRegion`(생성 의도)으로 칠한 것이며
**거리를 계산해 판정한 결과가 아니다.** STEP 03 에서 실제 편차 기준으로 대체한다.
`PointCloudRenderer.UpdateColors()` 를 `SetPoints()` 와 분리해 두었으므로,
그때 좌표를 다시 만들지 않고 색만 교체하면 된다.

## ⬜ 아직 검증되지 않은 것

- [ ] 원통과 점군이 화면에서 겹쳐 보이는가
- [ ] 세 구간이 설계한 각도·높이에 나타나는가
- [ ] 카메라 Orbit / Zoom / Pan / Reset / Fit
- [ ] **10만 점 렌더링 가능 여부와 체감 프레임**
- [ ] 10만 점에서 적절한 Point Size

→ [`MT-02`](../manual-tests/MT-02-design-cylinder-and-point-cloud.md) 수행.
