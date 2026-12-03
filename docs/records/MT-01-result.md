# MT-01 결과 — 점 렌더링 스모크 테스트

**결과: ✅ PASS · 채택 방식 = `MeshTopology.Points` + `PSIZE`**
실행 2026-12-04 06:57 · Unity 6.3 LTS (6000.3.30f1) · Editor Play (Game View)

절차 문서: [`manual-tests/MT-01`](../manual-tests/MT-01-point-render-smoke-test.md)

---

## 1. Console 실제 출력

```
[06:57:06] [SmokeTest] GraphicsDeviceType=Metal | Device=Apple M2 Max | API=Metal
           | maxTextureSize=16384 | mode=Points | points=100
[06:57:06] [SmokeTest] mesh rebuilt: mode=Points vertices=100
           bounds=Center: (0.00, 0.00, 0.00), Extents: (1.00, 0.60, 0.00)
```

`Extents (1.00, 0.60, 0.00)` 은 `Spread = (2, 1.2)` 의 절반으로, 계산과 일치한다.
Z 방향 extent가 0인 것은 스모크 테스트 점이 XY 평면에만 배치되기 때문이며 정상이다.

## 2. 판정 결과

| # | 항목 | 기대 | 실제 |
|---|---|---|---|
| C-2 | `GraphicsDeviceType` | Metal | ✅ **Metal** (Apple M2 Max) |
| C-3 | `vertices` | 100 | ✅ 100 |
| C-4 | `bounds` Extents ≠ 0 | 비어있지 않음 | ✅ (1.00, 0.60, 0.00) |
| C-5 | Game View 가시성 | 보임 | ✅ 10×10 격자, 균일한 사각형 |
| C-6 | 세 색상 구분 | 🟢🟠🔴 | ✅ 아래부터 녹색 33 / 주황 33 / 빨강 34 |
| C-7 | 카메라 이동 후 가시성 | 보임 | ✅ |
| C-8 | Console 오류 | 0건 | ✅ 0건 (Debug.Log 2건만) |

| 항목 | 기록 |
|---|---|
| Points 검증 소요 시간 | 약 15분 (30분 제한 내) |
| Quad 모드 | **미사용** — Points가 동작하여 전환 불필요 |
| EditMode 테스트 | ✅ 2/2 PASS (CLI 선행 실행) |

---

## 3. ★ 중간에 발견한 것 — Metal의 점 크기

최초 Play에서 **점 100개가 제각각 다른 거대한 사각형**으로 그려져 화면을 덮었다.
어떤 점은 수백 픽셀, 어떤 점은 1픽셀이었다. 색상은 세 가지 모두 정상이었다.

### 진단

색이 정상이었다는 사실이 범위를 좁혀주었다.

| 정상 작동 확인됨 | 문제 |
|---|---|
| Mesh 생성 (`vertices=100`) | |
| 셰이더 컴파일 및 실행 | |
| Vertex Color 전달 | |
| `bounds` / frustum culling | |
| | **래스터라이저가 읽을 점 크기 값이 비어 있음** |

Metal에서 점 크기는 vertex shader가 `[[point_size]]` 를 출력할 때 결정된다.
출력하지 않으면 **정의되지 않은(undefined) 값**이 들어간다.
초기 셰이더에는 그 출력이 없었다.

### 수정

```hlsl
struct v2f {
    float4 pos   : SV_POSITION;
    fixed4 color : COLOR;
    float  size  : PSIZE;    // Unity 가 Metal 의 [[point_size]] 로 변환
};
...
o.size = _PointSize;          // Material Inspector 에서 1~64 조절 가능
```

→ 균일한 6픽셀 정사각형 100개. 해결.

### 기록해 둘 사실

> **Metal에서 `MeshTopology.Points`의 점 크기는 `PSIZE`로 명시하면 동작한다.
> 명시하지 않으면 undefined이며, "안 보인다"가 아니라 "제멋대로 크게 보인다"로 나타난다.**

계획서 v1.1은 이 리스크를 "점이 1픽셀로 보여 사실상 안 보일 수 있음"으로 예상했는데,
실제 증상은 반대 방향이었다. 대응책(Quad 전환)은 결과적으로 불필요했다.

검증 환경: Apple M2 Max / Metal / Unity 6000.3.30f1.
다른 GPU·API에서 동일하게 동작한다고 일반화하지 않는다.

---

## 4. Quad 대안의 처리

`PointRenderSmokeTest.cs` 의 `RenderMode.Quad` 는 **코드에 남기되 사용하지 않는다.**
`PSIZE` 가 동작하지 않는 환경에 대한 대비책이다.
Quad는 점당 정점 4개 / 인덱스 6개이고 카메라를 향하는 빌보드 계산이 추가로 필요하므로,
Points가 동작하는 한 선택할 이유가 없다.

## 5. 남은 확인 사항

- [ ] 점 개수를 1,000 → 10,000 → 100,000 으로 늘렸을 때의 가시성과 프레임
- [ ] 10만 점에서 `PSIZE` 기반 점 크기가 적절한지 (점이 겹쳐 뭉개지지 않는지)
- [ ] `screenshots/` 에 Game View 캡처 저장

→ STEP 02에서 수행한다.
