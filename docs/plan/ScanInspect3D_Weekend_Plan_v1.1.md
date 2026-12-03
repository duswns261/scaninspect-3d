# ScanInspect 3D | 주말 개발 실행 계획

**계획서 v1.1 (설계 기준선) · 제품 목표 v0.1.0 · macOS / Unity + C# · 2026.12.03–12.06**  
디노 C# 응용 소프트웨어 직무 면접 대비 개인 PoC · 면접: 12월 7일(월) 저녁

## 00. 개정 이력 및 기준선

| 개정 항목 | v1.1 반영 사항 |
|---|---|
| 01 합성 데이터 | 주황색 전용 구간과 별도 노이즈 추가 |
| 02 렌더링 위험 | 목요일 Metal 100점 스모크 테스트 우선; 30분 후 대안 판단 |
| 03 좌표계 | 원통 Transform 및 단일 설계 기준 명시 |
| 04 테스트 | 동일 환경 순차/병렬 비트 단위 비교 |
| 05 산출물 | .app 및 30초 영상 선택화; 면접 준비 시간 확보 |
| 06 기술적 한계 | 정합 가정, 임의 Mesh와 설계 점군의 거리 문제 구분 |

프로젝트 주제·엔진·Core/Runtime/Tests 구조는 v1.0과 동일하다. 본 개정본을 구현 기준선으로 사용한다. 실제 검증으로 발견한 변경만 기록하고, 새 기능은 일요일 동결 이후로 미룬다.

## 01. 프로젝트 목표 및 변경 사항

설계 형상과 가상 스캔 점군(Point Cloud)의 공간적 편차를 계산하고, 공차 초과 지점을 시각화하는 산업용 3D 검증 프로그램을 개발한다. 맥북 한 대에서 구현·실행·검증하며, 3D 그래픽스뿐 아니라 기하학 연산, 순차/병렬 처리, 성능 측정, 테스트 역량을 증명한다.

| 항목 | 확정 사항 |
|---|---|
| 제품 / 저장소 | ScanInspect 3D / scaninspect-3d |
| 목표 버전 | v0.1.0 · 12월 6일 일요일 기능 동결 |
| 개발 환경 | macOS, Unity 6.3 LTS (6000.3 계열), C#, VS Code, Git |
| 렌더링 | 3D Built-In Render Pipeline, MeshTopology.Points + Vertex Color; 실패 시 Quad |
| 검증 | Core 순수 C#, Unity Test Framework / NUnit EditMode |
| 실행 결과 | Editor Play 시연, README, 테스트·성능 결과, 캡처 3장; .app·30초 영상 선택 |

### PlantView 3D에서 변경하는 이유

- 유지: Unity, macOS, C#, Core/Runtime 분리, NUnit, 단계별 개발과 실행 검증.
- 삭제: 설비 모니터링, Mock Telemetry, 4분할 UI, 객체 목록 동기화, 외부 OBJ 로딩, AABB 간섭 검사.
- 추가: 점군 생성·렌더링, 설계 표면 거리 계산, 공차 판정, 병렬 처리, 성능 비교.

디노의 3차원 설계 도면 정합성 검증 기술(등록특허 KR102037332B1)을 참고한 독립적인 학습 PoC다. 해당 특허의 형상 인식, 특징 추출, 도면 보정 기술을 재현하는 것은 아니다. 실제 스캐너, CAD/BIM 파일, ICP 정합, 임의 Mesh 최근접 표면 탐색은 범위 밖이다. 설계 모델과 가상 점군은 이미 동일한 좌표계에 있다는 가정으로 시작한다.

## 02. 요구사항과 완료 기준

| ID | 기능 | 완료 기준 |
|---|---|---|
| F01 | 설계 모델 생성 | 직선 원통형 배관 1개와 기준 축 표시; 여유 시 챔버 추가 |
| F02 | 카메라 제어 | Orbit, Zoom, Pan 또는 Reset; 마우스로 확인 |
| F03 | 가상 점군 생성 | Seed 고정, 정상/경계 근접/공차 초과 3구간 재현, 개수 지정 |
| F04 | 점군 렌더링 | Metal에서 검증된 Points 또는 Quad 및 Vertex Color; 10만 점 목표 |
| F05 | 표면 편차 계산 | 유한 원통 측면까지의 거리, 단위 일치 |
| F06 | 공차 시각화 | 허용 범위 / 경계 근접 / 초과 색상과 범례 |
| F07 | 결과 통계 | 점 개수, 초과 개수·비율, 평균·최대 편차 |
| F08 | 순차·병렬 처리 | 동일 계산 함수를 for / Parallel.For에서 사용 |
| F09 | 성능 비교 | 동일 입력, 워밍업 후 반복 측정, 동일 환경 비트 단위 일치 확인 |
| F10 | 자동화 테스트 | NUnit으로 거리·공차·통계·병렬 비트 단위 동등성 검증 |
| F11 (선택) | 100만 점 렌더링 | 32bit index 또는 분할, 메모리·응답성 기록 |
| F12 (선택) | 공간 탐색 최적화 | 설계 점군 확장 시 brute-force 비교 후 Voxel Grid / KD-Tree |
| F13 (선택) | 개별 점 선택 | 화면 좌표 기반 점 선택 및 편차 조회 |
| F14 (선택) | 공차 변경 | 기존 거리 배열의 재분류 및 색상 갱신 |

**필수 우선순위:** F01–F10 및 실행 검증. 100만 점은 Core 벤치마크부터 시도한다. 실제 10만 점 렌더링이 장비 제약으로 어렵다면 1만 점 등 가능한 규모를 기록하고, 실패/미완료 항목을 명시한다. F11–F14는 필수 구현 이후에만 진행한다.

### 화면 및 시연 시나리오

큰 3D Viewport + 작은 HUD로 구성한다. 설계 원통은 중립색 또는 반투명, 점군은 편차 색상으로 표시한다. Design / Scan / Deviation 표시 모드(최소한 가시성 전환), Run Analysis 버튼, 공차 및 통계 텍스트를 배치한다. 카메라를 회전한 뒤 주황색 경계 근접 구간과 빨간색 초과 구간을 확인하고, 순차 및 병렬 결과와 시간을 비교한다. 예시 수치를 실제 성능 결과처럼 표시하지 않는다.

## 03. macOS 개발 환경 준비

| 도구 | 설치 및 설정 |
|---|---|
| Unity Hub | https://unity.com/download |
| Unity Editor | Hub > Installs > Install Editor > 6.3 LTS 계열; 최신 호환 패치 선택 |
| VS Code | https://code.visualstudio.com/download · 기존 설치본 재사용 |
| Unity 확장 | VS Code Marketplace: Visual Studio Tools for Unity; 필요한 C# 확장 설치 |
| Git | git --version; 미설치 시 xcode-select --install 또는 기존 Git 설치 방법 사용 |
| Unity Test Framework | Window > Package Manager에서 설치/활성 여부 확인 |
| Blender | 선택; 이번 원통 모델은 Unity 기본 형상으로 충분 |

설치 전 Apple 메뉴 > 이 Mac에 관하여에서 칩(Intel/Apple Silicon), macOS 버전, 메모리, 여유 저장공간을 확인한다. Unity Editor의 지원 조건에 맞는 아키텍처를 선택한다. macOS Player 빌드는 선택이다. Hub에서 실제 제공 여부를 확인하되 추가 모듈 설치로 스모크 테스트를 지연시키지 않는다. Android/iOS/Windows 모듈, Unreal, WPF, 별도 .NET 10 SDK는 필수 사항이 아니다. Unity의 C# 런타임/API 호환성 기준으로 개발한다.

```bash
uname -m
sw_vers
df -h .
git --version
code --version
```

Hub에서 Universal이 아닌 3D Built-In 템플릿(실제 표시 명칭 확인)으로 `ScanInspect3D` 프로젝트를 생성한다. 저장 경로는 개인 작업 디렉터리. Unity > Settings/Preferences > External Tools에서 VS Code를 지정하고 C# 파일을 열어 연동을 확인한다. Unity 계정 및 사용 가능한 라이선스를 확인한다.

Git에는 Assets(모든 .meta 포함), Packages, ProjectSettings, README.md, AGENTS.md를 포함한다. Library, Temp, Logs, obj, UserSettings, Builds, IDE 자동생성 파일은 제외한다. 기존 PlantView 프로젝트의 AGENTS.md와 혼용하지 않는다. 회사 장비·CAD·로그는 사용하지 않는다.

## 04. 아키텍처 및 파일 구조

```text
scaninspect-3d/
├── Assets/ScanInspect3D/
│   ├── Core/                 # UnityEngine 비의존, noEngineReferences
│   │   ├── Models/ Geometry/ Sampling/ Analysis/ Benchmark/
│   │   └── ScanInspect3D.Core.asmdef
│   ├── Runtime/              # Core 참조, Unity API 사용
│   │   ├── Rendering/ Camera/ Controllers/ UI/
│   │   └── ScanInspect3D.Runtime.asmdef
│   ├── Tests/EditMode/        # Core 참조, Test Assemblies, Editor 전용
│   ├── Scenes/ Materials/ Shaders/
├── Packages/ ProjectSettings/
├── screenshots/              # 실제 캡처
├── README.md
├── ScanInspect3D_Weekend_Plan.md
└── AGENTS.md
```

| 클래스 | 책임 |
|---|---|
| Point3D | double 좌표, mm 기준 순수 C# 데이터 |
| IDesignSurface | 설계 표면까지의 거리 계약 |
| CylinderSurface | 유한 원통 측면의 거리 계산 |
| BoxSurface | 선택: 직육면체 표면 거리 |
| ScanPointGenerator | 고정 Seed, 정상/결함 점 생성 |
| DeviationAnalyzer | 동일 거리 함수로 순차/병렬 실행 |
| AnalysisResult | 편차 배열 및 집계 결과 |
| BenchmarkRunner | Stopwatch 기반 반복 측정 |
| PointCloudRenderer | Points 또는 Quad Mesh 생성, index 및 vertex color 반영 |
| OrbitCameraController | 카메라 회전, 확대, 이동 및 초기화 |
| AnalysisController | 분석 요청, 백그라운드 실행, 결과 반영 |

Core에 UnityEngine 또는 MonoBehaviour를 참조하지 않는다. Runtime에서 Core의 좌표와 색상 분류 결과를 Unity Vector3 / Color32로 변환한다. Core 테스트는 Unity 렌더링 없이 수행한다. 모든 클래스는 필요할 때 추가하며, 별도 서비스 계층을 과도하게 구성하지 않는다.

## 05. STEP 01 — 목요일 12/3 (2시간)

**목표: 설치 후 핵심 렌더링 위험을 먼저 제거한다.** 설치가 오래 걸리면 설치 및 프로젝트 정의를 완료하고 미검증 상태를 기록한다. Cube/Plane 꾸미기는 후순위다.

- [ ] 맥북 사양·여유 디스크·라이선스 확인, Unity Hub 및 Editor 설치.
- [ ] VS Code, Git, Unity 확장 확인; 3D Built-In 프로젝트 및 `InspectionScene.unity` 생성.
- [ ] Editor가 열리면 카메라 앞에 100개 점(녹색/주황색/빨간색)을 하나의 Mesh로 생성한다. MeshTopology.Points, 0..99 인덱스, bounds, Color32, vertex color를 읽는 unlit shader를 적용한다.
- [ ] Game View의 Play 상태에서 실제 Metal 사용 여부, 100점 가시성, 세 색상 구분, 카메라 이동 후 가시성, Console 오류를 확인한다. Scene View만으로 통과 처리하지 않는다.
- [ ] 최대 30분 동안 Points를 검증한다. 점 크기·색상·가시성이 불충분하면 Quad 대안으로 전환하고 이유를 기록한다. 기본 shader가 vertex color를 읽는다고 가정하지 않는다.
- [ ] 선택된 렌더링 방식으로 최소 재현 Scene을 저장한다. 이후 Core/Runtime/Tests asmdef, 빈 Core 테스트, .gitignore, README 초안 및 초기 Commit을 진행한다.

### 렌더링 대안과 판정 기준

| 구분 | Points (우선) | Quad (대안) |
|---|---|---|
| 점당 정점 / 인덱스 | 1 / 1 | 4 / 6 (삼각형 2개) |
| 10만 점 정점 수 | 100,000 | 400,000 |
| 점 크기 | shader/API 및 GPU에 의존 | quad 크기로 제어 |
| 색상 | vertex color shader | 동일하게 vertex color shader 필요 |
| 가시성 | Game View에서 확인 | 카메라 방향 billboard 및 가시성 검증 |

Quad는 점 전용 렌더링 제약을 우회하는 대안이지 Metal과 무관해지는 것은 아니다. 65,535 정점 초과 시 UInt32 또는 분할 Mesh를 적용한다. 100개 점에서 대안도 검증하고 이후 1천→1만→10만으로 증가한다. 점마다 GameObject를 만들지 않는다. 100점 테스트 실패 시 원인과 시도 내역을 남기고 금요일 첫 작업으로 해결한다. 핵심 렌더링 미검증 상태에서 대량 UI 구현을 시작하지 않는다.

학습: GameObject, Component, Mesh, Material/Shader, Vertex Color, Camera, Metal, Scene/Game View. 완료 기준: 실제 Game View에서 세 색상과 점 가시성 확인 및 선택한 방식 기록. 설치만 완료된 경우 미검증으로 표시한다. Commit: `chore: validate point cloud rendering on macOS`.

## 06. STEP 02 — 금요일 12/4 (2시간)

**목표: 설계 원통과 가상 스캔 점군을 화면에 표시.**

1. 설계 기준: Y축 유한 원통 측면, 반지름 500mm, 길이 2,000mm, 축 범위 [0, 2000]mm. Unity 1 unit = 1m. Core 설계 파라미터가 단일 기준이며 Runtime Transform은 가능하면 이를 통해 설정한다. 기본 Cylinder의 높이 2, 지름 1에 맞춰 Position (0,1,0), Rotation (0,0,0), Scale (1,1,1), Parent Transform Identity를 설정한다. Inspector와 월드 좌표에서 y=0~2m, 반지름 0.5m를 확인한다. 일반화 시 scale=(2R/1000,L/2000,2R/1000), position=(0,L/2000,0)이다 (R,L은 mm). 기본 원통 Mesh는 삼각형 근사이며 수학적 원통 측면이 계산 기준이다. 끝단 cap은 계산에서 제외한다.
2. `ScanPointGenerator` 작성. 고정 Seed로 각도 θ, 축 위치 y를 샘플링하고 반지름 방향 오프셋과 노이즈를 더한다. 두 결함 구간은 서로 겹치지 않는 각도·높이 영역으로 정의한다. 아래 수치는 합성 데이터 설계값이다.

| 구간 | 반경 오프셋 | 노이즈 | 예상 절대 편차 |
|---|---|---|---|
| 정상 (녹색) | 0mm | ±1mm | 0~1mm |
| 경계 근접 (주황) | 4.5mm | ±0.3mm | 4.2~4.8mm |
| 공차 초과 (빨강) | 12mm | ±1mm | 11~13mm |

예시 영역: 주황 θ=30~60°, y=300~700mm; 빨강 θ=180~240°, y=1200~1600mm. 고정 Seed와 영역별 최소 표본을 보장해 세 색상이 실제로 생성되는지 확인한다. 이 구간 정의는 구현용 예시이며 실측값이 아니다.

3. `PointCloudRenderer`: 목요일에 통과한 렌더링 방식을 사용한다. Points는 vertices와 indices(0..N-1), Quad는 점당 4정점/6인덱스로 구성한다. 65,535 정점 초과 시 UInt32를 먼저 지정하거나 분할 Mesh를 사용하고 bounds를 갱신한다. 1천 점부터 점진적으로 증가한다.
4. vertex color shader로 세 구간을 표시한다. 목요일 스모크 테스트가 미완료라면 우선 완료한다. 설계 원통을 숨기거나 반투명 표시하여 내부 점 가림을 확인한다. 점마다 GameObject를 생성하지 않는다.
5. 카메라 Orbit/Zoom/Reset부터 구현한다. Pan은 시간 허용 시 추가. Legacy Input API 사용 시 Active Input Handling을 Old 또는 Both로 맞추고 실제 동작을 확인한다.

```csharp
// Runtime 예시: mm -> m, 순수 Core 좌표를 Unity 좌표로 변환
var position = new Vector3(
    (float)(point.X / 1000.0),
    (float)(point.Y / 1000.0),
    (float)(point.Z / 1000.0));
```

완료 기준: 설계 원통과 재현 가능한 점군이 겹쳐 보이고, 카메라 조작이 가능하다. 정상/경계 근접/초과 지점의 위치와 단위가 올바른지 첫 커밋 전에 확인한다. Commit: `feat: render synthetic scan points and design surface`.

학습: Vertex, Mesh topology, Index Buffer, Vertex Color, Camera Projection, Local/World 좌표계, Unity 단위 변환.

## 07. STEP 03 — 토요일 12/5 (5시간)

### 7.1 편차 계산과 공차 판정 (약 1시간 30분)

처음에는 임의 CAD Mesh가 아닌 수학적으로 정의된 원통의 측면 거리를 계산한다. Y축이 원통 축이고 중심축이 원점, 측면 축 범위가 [0, L]일 때 r = sqrt(x² + z²), dy = max(0, -y, y-L)이다. 측면까지의 최소 거리는 sqrt((r-R)² + dy²)이다. 이 정의는 유한 원통의 측면만 대상으로 하며 끝단 면(cap)을 포함하지 않는다. 화면에 표시되는 설계 형상과 계산 대상을 일치시키고 이 제약을 README에 적는다.

```csharp
// Core 예시 (mm). 입력값 유효성 검증은 별도 구현.
public double DistanceTo(Point3D p)
{
    double radial = Math.Sqrt(p.X*p.X + p.Z*p.Z);
    double dr = radial - Radius;
    double dy = Math.Max(0, Math.Max(-p.Y, p.Y-Length));
    return Math.Sqrt(dr*dr + dy*dy);
}
```

공차 T=5mm (기본값). d > T는 초과(빨강), 0.8T <= d <= T는 경계 근접(주황), d < 0.8T는 정상(녹색). 정확히 T인 점은 PASS. 근접 색상은 시각화 구분일 뿐 합격 기준을 바꾸지 않는다. 거리 절댓값과 방향성 있는 signed distance의 차이를 설명한다. 평균, 최대 및 초과 개수/비율을 계산한다. 빈 입력은 명시적으로 거절하거나 정의된 빈 결과를 반환한다.

### 7.2 순차 및 병렬 처리 (약 1시간 15분)

동일한 `IDesignSurface.DistanceTo()` 함수를 두 모드에서 사용한다. 입력 점 배열은 불변으로 취급하고 결과 배열은 인덱스별 독립적으로 기록한다. 모든 계산이 끝난 후 동일한 순차 집계 함수를 호출해 통계의 비교 가능성을 유지한다. 공유 카운터에 동시 쓰기하지 않는다.

```csharp
// Core: 동일한 거리 함수, 분리된 출력 배열
for (int i = 0; i < points.Length; i++)
    distances[i] = surface.DistanceTo(points[i]);

Parallel.For(0, points.Length, i =>
    distances[i] = surface.DistanceTo(points[i]));
```

Runtime의 분석 실행 흐름: Main Thread에서 입력 스냅샷 생성 → Task.Run에서 순수 Core 연산(순차 또는 Parallel.For) → Main Thread에서 Mesh 색상 및 HUD 반영. Unity API는 worker thread에서 사용하지 않는다. 메인 스레드에서 시작된 await가 정상적으로 Unity 컨텍스트로 복귀하는지 확인한다. 필요시 메인 스레드 반영을 명시적으로 예약한다. 분석 중 버튼 비활성화, 중복 실행 방지, 예외 처리, 종료/씬 전환 후 결과 반영 방지를 포함한다. 실제 취소는 CancellationToken을 처리하는 경우에만 지원한다고 표시한다.

동일 프로세스·런타임·CPU에서 같은 거리 함수와 입력, 인덱스별 독립 출력, 동일 순차 집계를 전제로 순차/병렬 결과의 double 비트 패턴 일치를 검증한다. NaN/Infinity는 입력 검증에서 거절한다. 다른 런타임/CPU의 결과까지 비트 일치를 보장하지 않는다.

### 7.3 HUD 및 색상 반영 (약 1시간 15분)

최소한의 Canvas/TextMeshPro 또는 단순 디버그 HUD를 구성한다. Run Analysis(Sequential/Parallel), 설계/점군 표시, Total Points, Out of Tolerance, Mean, Max, Tolerance 및 계산 시간 표시. 실제 분석 결과에 기반해 Color32 배열을 만들고 Mesh.colors32를 갱신한다. 점군 위치 전체를 다시 생성하지 않는다. 복잡한 패널, 점 클릭, 실시간 슬라이더는 후순위.

### 7.4 통합 검증 및 여유 (1시간)

1천 → 1만 → 10만 점 순으로 증가하며 검증. 같은 입력의 순차/병렬 비트 단위 결과 일치, 세 구간 색상, 통계와 UI 응답성을 확인한다. 오류가 있으면 신규 기능보다 해결을 우선한다. Commit: `feat: analyze deviation with sequential and parallel modes`.

## 08. STEP 04 — 일요일 12/6 (5시간)

### 8.1 NUnit EditMode 테스트 (1시간)

| TC | 입력/시나리오 | 기대 결과 |
|---|---|---|
| T01 | 반지름 R, 축 범위 내부 | 0mm |
| T02 | R+3mm 및 R-3mm | 각각 3mm |
| T03 | R+3mm, 축 끝단 바깥 4mm | 5mm (측면 경계 기준) |
| T04 | d = 3.99 / 4 / 4.99 / 5 / 5.01mm | 녹색 / 주황 / 주황 / 주황 / 빨강 (마지막만 FAIL) |
| T05 | 편차 [0, 3, 9]mm, T=5 | 평균 4, 최대 9, 초과 1 |
| T06 | 동일 Seed 및 설정 | 동일 점군, 3구간 존재 및 편차 범위 확인 |
| T07 | 동일 점군 순차/병렬 | 배열·평균·최대 비트 일치, 분류 및 초과 개수 완전 일치 (동일 환경) |
| T08 | 빈 입력, NaN/Infinity, 잘못된 반지름 | 정의된 검증 실패 정책 |

수학적 기대값 테스트(T01~T03, T05)는 부동소수점 허용오차(예: 1e-9 mm)를 적용할 수 있다. T07은 동일 환경에서 아래 방식으로 비교하며 허용오차를 두지 않는다.

```csharp
for (int i = 0; i < sequential.Length; i++)
    Assert.That(BitConverter.DoubleToInt64Bits(parallel[i]),
        Is.EqualTo(BitConverter.DoubleToInt64Bits(sequential[i])));
```

배열 길이, 분류 및 초과 개수도 비교한다. 평균·최대 편차는 동일 순차 집계 후 비트 단위로 비교한다.

Window > General > Test Runner > EditMode에서 테스트를 실행한다. 실제 메뉴 명칭은 Editor 설치 버전에 맞게 확인한다. 실패 및 미실행을 PASS로 기록하지 않는다. 렌더링·카메라·색상은 별도의 수동 테스트로 기록한다.

### 8.2 성능 측정 (1시간)

| Point Count | Sequential median (ms) | Parallel median (ms) | Speedup | 결과 일치 |
|---:|---|---|---|---|
| 1,000 | 미측정 | 미측정 | - | 미검증 |
| 10,000 | 미측정 | 미측정 | - | 미검증 |
| 100,000 | 미측정 | 미측정 | - | 미검증 |
| 1,000,000 | 미측정 | 미측정 | - | 미검증 |

동일 Seed, 동일 배열, 동일 거리 함수 및 집계 방식. 두 모드 각각 워밍업 후 5회 이상 반복, 중앙값 기록. Stopwatch는 Core 분석 구간만 측정(할당/집계 포함 여부 동일), 점 생성·Task.Run 스케줄링·Mesh 갱신은 별도 측정. Speedup = 순차 중앙값 / 병렬 중앙값. 0ms 표시는 정밀도를 높이고, 실제 0 분모는 비율 미산정. Mac 칩, 코어 수, RAM, Unity 버전, Editor/Player 여부와 빌드 설정 기록. 100만 점은 메모리 여건에 따라 중단 가능. 작은 연산에서는 병렬 오버헤드 때문에 느려질 수 있으며 그 결과도 기록한다.

### 8.3 최적화 (선택, 별도 시간 여유 시)

우선 단순 형상의 해석적 거리 계산을 완료한다. Brute-force 점-점 탐색은 설계 표면을 이산 샘플로 근사하는 다른 문제이며, 정확한 점-표면 거리와 구분한다. Voxel Grid/KD-Tree는 임의 설계 점군의 최근접 탐색을 확장할 경우에만 시도한다. 인접 셀만 탐색하면 정확한 최근접점이 보장되지 않으므로 종료 조건과 brute-force 기준 결과를 검증한다. 필수 기능이 미완료라면 전부 생략한다.

### 8.4 Editor Play 수동 검증 및 기능 동결 (1시간)

Editor Play에서 모델/점 표시, 세 색상·범례, 카메라, 반복 분석, 순차/병렬 일치, HUD, 분석 중 UI 응답, 종료/씬 변경 시 안전성을 확인한다. 오류를 수정하고 실제 미완료 항목을 기록한 뒤 기능을 동결한다. .app은 필수가 아니다. 여유가 있다면 Build Profiles에서 macOS 및 현재 Mac 아키텍처를 선택하고 `InspectionScene`을 등록하여 `Builds/macOS/ScanInspect3D.app`으로 빌드한다. Finder 직접 실행까지 별도 확인하며 서명/공증 없는 앱의 타인 Mac 실행을 보장하지 않는다.

### 8.5 README, 시연 자료, 면접 준비 (2시간)

README에 목적·범위·실행 방법·구조·알고리즘·단위·실제 테스트 결과·벤치마크 표·한계·실행 화면을 담는다. 캡처 3장(설계+점군, 세 구간 편차 시각화, 성능 결과)을 우선 확보한다. Editor Play 시연을 기본으로 준비하고 30초 녹화와 .app은 시간 여유 시 선택한다. 실제 결과만 기록한다. `git status` 확인 후 커밋·Push, 완료 기준을 충족하면 `v0.1.0` 태그를 만든다. 일요일 저녁 기능 동결, 남은 시간은 알고리즘·스레드·검증 결과 설명 연습에 사용한다. 월요일은 코드 복습과 답변 연습만 진행한다.

README에 다음 한계와 다음 단계를 명시한다.

> 현재 PoC는 설계 모델과 가상 스캔 점군이 동일한 좌표계에 정렬되어 있다고 가정하며, 수학적으로 정의된 유한 원통의 측면에 대한 편차를 계산한다. 끝단 면과 실제 스캔 파일은 범위 밖이다. 임의 CAD Triangle Mesh를 지원하려면 Point-to-Triangle Distance 및 BVH/AABB Tree 등 최근접 표면 탐색 최적화가 필요하다. 설계 데이터 자체가 점군이면 Point-to-Point Distance 및 KD-Tree/Voxel Grid를 고려할 수 있다. 실제 현장 데이터에서는 Registration이 선행되어야 하며, 향후 실제 점군 파일 로딩·좌표 정합·임의 형상 편차 분석·대용량 렌더링으로 확장할 수 있다.

## 09. 14시간 일정 및 축소 기준

| 날짜 | 시간 | 핵심 목표 |
|---|---:|---|
| 12/3 목 | 2h | 설치·100점 Metal 스모크 테스트·대안 판단 |
| 12/4 금 | 2h | 원통 Transform·3구간 점군·카메라 |
| 12/5 토 | 5h | 편차·공차·병렬 처리·최소 HUD |
| 12/6 일 | 5h | 테스트·측정·기능 동결·README·캡처·답변 연습 |
| 합계 | 14h | v0.1.0 PoC 목표 |

14시간은 계획 추정치이며 설치/그래픽스 문제에 따라 달라진다. P0: 핵심 렌더링·편차·공차·병렬 처리. P1: NUnit·성능 측정·비트 일치 검증. P2: README·캡처 3장·Editor Play 시연. P3: .app·30초 영상·추가 최적화. 시간 부족 시 P3 및 챔버·100만 점 렌더링·개별 점 선택·공차 슬라이더를 먼저 제외하고, UI 외관·Pan을 줄인다. 원통 하나, 점군 렌더링, 정확한 거리 계산, 순차/병렬 비교 및 테스트를 보존한다. 최소 성능 실험은 실제 처리 가능한 점 개수에서 수행한다. 미완료 항목 및 실행 불가 사항은 README에 남긴다.

## 10. 면접에 가져갈 기술 경험

- 그래픽스: Mesh와 점군의 차이, Index Buffer, Vertex Color, 렌더링 파이프라인, 좌표계·카메라.
- 기하학: 점-표면 거리와 점-점 거리 차이, mm/m 단위, 공차 판정, 합성 데이터 한계.
- 동시성: async/await와 병렬 처리의 차이, Task.Run, Parallel.For, 공유 상태 및 race condition, Unity Main Thread 제약.
- 검증: 동일 입력/출력 비교, 워밍업·반복 측정, 성능 병목과 오버헤드, 자동·수동 테스트 구분.
- 설계: Core의 엔진 비의존, Runtime에서 Unity API 호출. WPF 등으로 이전할 때 Core 재사용 가능성을 검토하되 런타임 호환성과 렌더링 연동은 별도 검증한다.

면접 답변 예시(실제로 완료한 항목만 사용): “3D 실무 경험은 아직 없지만 설계 모델과 가상 스캔 점군의 편차를 확인하는 PoC를 만들었습니다. Mac 환경에서 실행 검증을 위해 Unity를 선택했고, 계산 로직을 엔진과 분리해 순차·병렬 처리 및 정확성을 비교했습니다. 실제 스캔 정합이나 임의 CAD 분석은 아직 범위 밖입니다.”

## 11. 공식 참고 자료 및 작업 시작

- Unity 설치: https://unity.com/download
- Unity 6 릴리스: https://unity.com/releases/unity-6
- MeshTopology.Points: https://docs.unity3d.com/6000.0/Documentation/ScriptReference/MeshTopology.Points.html
- Mesh.indexFormat: https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Mesh-indexFormat.html
- Unity Assembly Definition: https://docs.unity3d.com/6000.0/Documentation/Manual/assembly-definition-files.html
- Unity 비동기/스레드 관련: https://docs.unity3d.com/6000.0/Documentation/Manual/async-awaitable-continuations.html
- Microsoft 병렬 처리 유의사항: https://learn.microsoft.com/dotnet/standard/parallel-programming/potential-pitfalls-in-data-and-task-parallelism
- 디노 등록특허 참고: https://patents.google.com/patent/KR102037332B1/ko

참고 자료는 기존 논의 및 공식 문서 경로를 정리한 것이며, 실제 설치 패키지·API 호환성은 로컬 환경에서 확인한다. 이 문서는 개발 계획이며 실행 결과나 성능 개선을 보증하지 않는다. Mac 사양 및 Unity 실행 여부는 아직 미검증이다.

### AI 에이전트 최초 요청

`AGENTS.md`와 `ScanInspect3D_Weekend_Plan.md`를 읽고 STEP 01만 수행해라. 먼저 실제 설치 상태와 Unity 버전, 프로젝트 구조를 확인하고 수정할 파일과 계획을 알려라. Unity 설치 및 수동 Scene 설정이 필요한 경우 메뉴와 Inspector 조작 절차를 제시해라. Editor가 열리면 100점 Points + Vertex Color Metal 스모크 테스트를 최우선으로 수행하고 최대 30분 후 Quad 대안 여부를 판단하라. 통과 또는 미검증 상태를 기록한 뒤 가능한 범위에서 초기 Scene, asmdef 및 테스트 환경을 구성하라. 실제 실행한 검증과 미실행 검증을 구분하여 보고하고 다음 단계는 진행하지 마라.
