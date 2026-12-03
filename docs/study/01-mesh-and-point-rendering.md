# 01 — Mesh와 점군 렌더링

**대상 코드:** `Assets/ScanInspect3D/Runtime/Rendering/PointRenderSmokeTest.cs`,
`Assets/ScanInspect3D/Shaders/VertexColorUnlit.shader`
**관련 단계:** STEP 01 (스모크 테스트) → STEP 02 (실제 점군 렌더링)
**읽는 목적:** 면접에서 "점 10만 개를 어떻게 그렸나"에 스스로 답하기 위해.

---

## 0. 스모크 테스트가 답하려는 질문 하나

> **"점 10만 개를 macOS에서 실제로 그릴 수 있는가?"**

이것만 확인한다. 계산도 없고 스캔 데이터도 없다.
가장 모르는 것을 가장 먼저 확인하는 것이 계획서 v1.1 개정의 핵심이었다.

금요일에 점군을 만들고 토요일에 거리 계산을 다 해놓은 뒤
**일요일에 "점이 화면에 안 보이네"를 발견하면 프로젝트가 끝난다.**
그래서 렌더링 리스크를 맨 앞으로 당겼다.

---

## 1. GameObject = 껍데기, Component = 기능

Unity의 기본 모델이다. C#으로 치면 **GameObject는 `List<Component>`를 가진 컨테이너**이고,
기능은 전부 붙이는 컴포넌트에 있다. 상속이 아니라 **조합(composition)** 이다.

점을 그리려면 세 개가 한 세트다.

| 컴포넌트 | 역할 |
|---|---|
| `MeshFilter` | **무엇을** 그릴지 — 정점 데이터(Mesh)를 보관 |
| `MeshRenderer` | **어떻게** 그릴지 — Material(Shader) 적용, draw call 발행 |
| `Transform` | **어디에** 그릴지 — 위치/회전/크기. 모든 GameObject가 기본 보유 |

```csharp
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
```

이 속성이 있으면 Inspector에서 스크립트를 붙일 때 두 컴포넌트가 자동으로 같이 붙는다.
빠뜨려서 "왜 안 보이지" 하는 사고를 막는 장치다.

---

## 2. 핵심 — Mesh는 배열 두 개다

3D 그래픽스가 어려워 보여도 실체는 단순하다.

```
정점 배열 (vertices):  Vector3[]  — 공간상의 점 좌표들
인덱스 배열 (indices):  int[]      — "그 점들을 어떻게 이어서 그릴 것인가"
```

GPU는 이 둘을 받아 그린다.
**같은 정점 배열이라도 인덱스 해석 방식에 따라 완전히 다른 그림이 나온다.**
그 해석 방식을 지정하는 것이 `MeshTopology`다.

### Points 모드

```csharp
for (int i = 0; i < pointCount; i++)
{
    vertices[i] = SamplePosition(i);
    colors[i]   = SampleColor(i);
    indices[i]  = i;              // 정점 1개 = 점 1개
}
mesh.SetIndices(indices, MeshTopology.Points, 0);
```

인덱스가 `0, 1, 2, 3, ...`이다. GPU에게 **"인덱스 하나당 점 하나를 찍어라"** 라고 말하는 것.
점 100개 = 정점 100개. 가장 효율적이다.

### Quad 모드 (대안)

```csharp
indices[t + 0] = v + 0;   // 삼각형 1
indices[t + 1] = v + 1;
indices[t + 2] = v + 2;
indices[t + 3] = v + 0;   // 삼각형 2
indices[t + 4] = v + 2;
indices[t + 5] = v + 3;
mesh.SetIndices(indices, MeshTopology.Triangles, 0);
```

인덱스를 **3개씩 묶어 삼각형 하나**로 해석한다.
점 하나를 사각형으로 그리려면 삼각형 2개가 필요하므로 정점 4개 / 인덱스 6개.

| | Points | Quad |
|---|---|---|
| 점 1개당 정점 | 1 | 4 |
| 점 1개당 인덱스 | 1 | 6 |
| **10만 점 정점 수** | 100,000 | **400,000** |
| 점 크기 제어 | ❌ GPU/드라이버가 결정 | ✅ `quadSize`로 직접 |
| 카메라 방향 대응 | 불필요 | 빌보드 계산 필요 |

### 왜 Quad 대안이 필요한가

macOS의 그래픽 API는 **Metal**이다.
Metal에는 OpenGL의 `gl_PointSize`에 해당하는, 셰이더에서 점 크기를 키우는 수단이 없다.
그래서 `MeshTopology.Points`로 그린 점이 **화면에 1픽셀로만** 찍힐 수 있다.
10만 개의 1픽셀 점은 사실상 보이지 않는다.

Quad는 이 제약을 삼각형으로 우회하는 것이다.
**단, Quad가 "Metal과 무관해지는" 것은 아니다.** 똑같이 Metal 위에서 그려지고,
정점 수가 4배가 되는 비용을 치른다. 어디까지나 대안이지 상위 호환이 아니다.

> 한 스크립트에 두 모드를 모두 넣어둔 이유: Inspector 드롭다운만 바꿔
> 30분 안에 판정할 수 있게 하기 위해. 판정 절차는 `manual-tests/MT-01`.

### ★ 왜 점마다 GameObject를 만들지 않는가

면접에서 물어볼 가능성이 높은 지점이다.

```
GameObject 10만 개 → Transform 10만 개 갱신 + draw call 10만 번 → 프레임 사망
Mesh 1개          → draw call 1번                               → 문제없음
```

**draw call**은 CPU가 GPU에게 "이것을 그려라" 하고 보내는 명령이다. 이것이 비싸다.
점군 렌더링의 본질은 **"수십만 개를 draw call 1번으로 묶는 것"** 이다.

---

## 3. Vertex Color — 색을 정점에 심는다

색을 Material이나 텍스처가 아니라 **정점의 속성으로** 넣는다.
정점마다 좌표 옆에 `Color32`(R,G,B,A 각 1바이트)를 하나씩 달아둔다.

**왜 이렇게 하는가 — STEP 03의 전제이기 때문이다.**

```csharp
mesh.colors32 = newColors;   // 색상 배열만 교체
// 정점 좌표는 그대로. Mesh 재생성 없음.
```

공차를 5mm → 7mm로 바꾸면 **색만 다시 칠하면 된다.** 점 위치를 다시 만들 필요가 없다.

| 방식 | 문제 |
|---|---|
| Material 색상 | Material 하나당 색 하나 → 점마다 다른 색 불가 |
| 점마다 Material | draw call 폭발 → 성능 사망 |
| **Vertex Color** | ✅ 정점마다 다른 색, draw call 1번 유지 |

`Color32`를 쓰는 이유는 `Color`(float 4개 = 16바이트)보다 **4배 작기 때문**이다(4바이트).
10만 점이면 1.6MB vs 400KB 차이다.

---

## 4. `indexFormat = UInt32` — 안 하면 65,535에서 깨진다

```csharp
_mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
```

인덱스 배열의 기본 타입은 `ushort`(16비트)이고 최대값이 **65,535**다.
10만 점을 넣으면 65,536번부터 표현이 안 되어 깨진다.

100점 테스트에는 필요 없지만 **처음부터 켜두었다.**
10만 점으로 올리는 STEP 02에서 "왜 점이 잘려 보이지?"로 시간을 날리는 것을 막기 위해서다.
비용은 인덱스 메모리 2배(2→4바이트)인데 10만 점이면 400KB다. 무시해도 된다.

---

## 5. `bounds` — 점군 디버깅 1순위 함정

```csharp
_mesh.RecalculateBounds();
```

`bounds`는 Mesh를 감싸는 **축 정렬 직육면체(AABB, Axis-Aligned Bounding Box)** 다.

Unity는 매 프레임 "이 bounds가 카메라 시야(frustum) 안에 들어오는가?"를 먼저 판단하고,
아니면 **아예 그리지 않는다.** 이것이 **frustum culling**이다.
10만 개를 일일이 검사하지 않고 상자 하나로 처리하는 최적화다.

문제는 — **bounds가 비어 있으면(0 크기) 점이 화면 정중앙에 있어도 그려지지 않는다.**
정점을 직접 채우는 경우 bounds가 자동 갱신되지 않을 수 있어 명시적으로 호출했다.

> 점이 안 보일 때 확인 순서: ① Material 할당 ② bounds ③ 카메라 위치 ④ 점 크기

---

## 6. Shader — 실제 로직은 3줄

`VertexColorUnlit.shader` 51줄 중 주석을 빼면 이것이 전부다.

```hlsl
v2f vert(appdata v) {
    o.pos   = UnityObjectToClipPos(v.vertex);   // ① 좌표 변환
    o.color = v.color;                           // ② 색을 그대로 전달
    return o;
}
fixed4 frag(v2f i) : SV_Target {
    return i.color;                              // ③ 그 색으로 픽셀을 칠함
}
```

### ① `UnityObjectToClipPos` — 4단계 변환을 한 줄로

```
Local(Object)  →  World   →  View        →  Clip
모델 내부 좌표    씬 전체    카메라가 원점    -1~1 정규화
                  좌표       인 좌표          (화면 투영 완료)
```

"3D 좌표가 어떻게 2D 화면이 되는가"를 물으면 이 파이프라인을 말하면 된다.
이후 GPU가 **Rasterization**(삼각형/점을 픽셀 격자로 변환)을 수행하고,
각 픽셀마다 `frag`가 한 번씩 호출된다.

`vert`는 **정점마다 1회**, `frag`는 **픽셀마다 1회** 실행된다. 호출 횟수가 다르다.

### ② `appdata`의 `COLOR` 시맨틱

```hlsl
struct appdata {
    float4 vertex : POSITION;
    fixed4 color  : COLOR;   // Mesh.colors32 가 여기로 들어온다
};
```

`: POSITION`, `: COLOR` 는 **시맨틱(semantic)** 이다.
"이 필드에 Mesh의 어떤 데이터를 연결할지" GPU에게 알려주는 이름표다.
`mesh.colors32`에 넣은 배열이 자동으로 `v.color`로 들어온다.

**기본 셰이더(Standard 등)는 vertex color를 읽지 않는다.** 그래서 직접 작성했다.

### ③ `unlit` — 조명을 일부러 껐다

조명을 켜면 점의 **법선(normal)** 방향에 따라 색이 어두워진다.
그런데 편차 색상은 **데이터를 표현하는 색**이지 물체의 표면색이 아니다.
조명 때문에 빨간 점이 어두워지면 "공차 초과"라는 정보가 왜곡된다.
계측 시각화에서 unlit을 쓰는 이유다.

### ④ `Cull Off` — 뒷면도 그린다

보통 삼각형은 뒷면을 버려서(back-face culling) 성능을 아낀다.
점과 빌보드는 앞뒤 개념이 없으므로 꺼야 한다. 안 끄면 카메라를 돌렸을 때 절반이 사라진다.

---

## 7. 생명주기와 네이티브 메모리

```csharp
private void Start()     { LogGraphicsEnvironment(); Rebuild(); }
private void OnDestroy() { if (_mesh != null) Destroy(_mesh); }
```

| 메서드 | 호출 시점 |
|---|---|
| `Awake` | 객체 생성 직후 (다른 객체 참조 전) |
| `Start` | 첫 프레임 직전 1회 |
| `Update` | 매 프레임 |
| `OnDestroy` | 파괴 직전 |

**`OnDestroy`에서 Mesh를 직접 `Destroy`하는 이유** — C# 개발자가 자주 놓치는 지점이다.

`new Mesh()`로 만든 객체는 **C# 쪽 래퍼일 뿐이고 실제 데이터는 네이티브(C++) 메모리**에 있다.
**GC가 수거하지 못한다.** 안 지우면 Play를 반복할 때마다 메모리가 쌓인다(에디터에서 특히 티난다).

`[ContextMenu("Rebuild Mesh")]`는 Inspector 우측 상단 ⋮ 메뉴에 항목을 만들어준다.
Play 중에 값을 바꾸고 바로 다시 생성해볼 수 있다.

---

## 8. 면접 예상 질문

| 질문 | 답의 뼈대 |
|---|---|
| 점 10만 개를 어떻게 그렸나? | GameObject가 아니라 Mesh 1개, draw call 1번. 정점 배열 + 인덱스 배열 |
| `MeshTopology.Points`와 `Triangles`의 차이는? | 같은 정점 배열을 인덱스 1개 = 점 1개로 보느냐, 3개 = 삼각형 1개로 보느냐 |
| 왜 Quad로 바꿨나? (그렇게 됐다면) | Metal에 점 크기 제어 수단 없음 → 1픽셀 → 정점 4배를 감수하고 빌보드로 전환. **실측 후 결정** |
| 색상을 어떻게 갱신하나? | Vertex Color. `colors32` 배열만 교체, 좌표 재생성 없음 |
| 65,535 제한을 아는가? | 16bit 인덱스 한계. `IndexFormat.UInt32`로 해결 |
| 조명을 왜 껐나? | 편차 색상은 데이터. 조명으로 왜곡되면 계측 정보가 손상됨 |
| vertex shader와 fragment shader의 차이는? | 정점마다 1회 vs 픽셀마다 1회. 전자는 좌표 변환, 후자는 색 결정 |
| Mesh를 왜 `Destroy` 하나? | 네이티브 메모리라 GC 대상이 아님 |

---

## 9. 다음에 읽을 것

- [02 — 편차 거리 계산](02-deviation-distance-math.md) — 이 점들에 어떤 색을 줄지 결정하는 수식
- 실행 절차: [MT-01 — 점 렌더링 스모크 테스트](../manual-tests/MT-01-point-render-smoke-test.md)
