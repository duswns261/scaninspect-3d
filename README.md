# ScanInspect 3D

설계 형상과 가상 스캔 점군(Point Cloud)의 공간적 편차를 계산하고, 공차 초과 지점을
색상으로 시각화하는 macOS용 산업 3D 검증 PoC.

> **상태: v0.1.0 개발 중 (STEP 01).** 아래 성능·테스트 결과는 실제 측정 후에만 채운다.
> 현재 Unity Editor 미설치 상태이며 렌더링 검증은 완료되지 않았다.

## 범위

| 포함 | 제외 |
|---|---|
| 수학적으로 정의된 유한 원통 **측면**까지의 거리 | 끝단 면(cap), 임의 CAD/OBJ Mesh |
| 고정 Seed 합성 점군 (정상/경계 근접/초과 3구간) | 실제 스캐너, 실제 점군 파일 로딩 |
| 공차 판정 및 통계 | ICP 정합(Registration) |
| 순차 / `Parallel.For` 처리 및 성능 비교 | DB, MQTT, AI, CAD 편집 UI |

설계 모델과 가상 점군은 **이미 동일한 좌표계에 정렬되어 있다고 가정**한다.

## 구조

```
Assets/ScanInspect3D/
├── Core/      # 순수 C#. UnityEngine 참조 없음(noEngineReferences). mm, double 단위
├── Runtime/   # Unity API 담당. 렌더링, 카메라, HUD, 생명주기. mm -> m 변환
├── Tests/     # NUnit EditMode. Core만 참조
├── Scenes/ Materials/ Shaders/
```

`Core`는 엔진에 의존하지 않으므로 Unity 없이 테스트할 수 있고, 다른 UI 프레임워크로
옮길 때 재사용 여지가 있다(런타임 호환성·렌더링 연동은 별도 검증 필요).

## 실행 방법

1. Unity Hub에서 이 폴더를 프로젝트로 추가한다 (`ProjectSettings/ProjectVersion.txt` 버전 사용).
2. `Assets/ScanInspect3D/Scenes/InspectionScene.unity`를 열고 Play.
3. 테스트: `Window > General > Test Runner > EditMode > Run All`.

## 테스트 결과

미실행. STEP 04에서 실제 결과를 기록한다.

## 성능 측정

미측정. 측정 시 Mac 칩/코어 수/RAM/Unity 버전/Editor·Player 여부를 함께 기록한다.

## 알려진 한계 및 다음 단계

현재 PoC는 설계 모델과 가상 스캔 점군이 동일한 좌표계에 정렬되어 있다고 가정하며,
수학적으로 정의된 유한 원통의 **측면**에 대한 편차를 계산한다. 끝단 면과 실제 스캔
파일은 범위 밖이다. 임의 CAD Triangle Mesh를 지원하려면 Point-to-Triangle Distance와
BVH/AABB Tree 같은 최근접 표면 탐색 최적화가 필요하다. 설계 데이터 자체가 점군이면
Point-to-Point Distance와 KD-Tree/Voxel Grid를 고려할 수 있다. 실제 현장 데이터에서는
Registration이 선행되어야 한다.

## 고지

디노의 3차원 설계 도면 정합성 검증 기술(등록특허 KR102037332B1)을 **참고한 독립적인
학습 PoC**이며, 해당 특허의 형상 인식·특징 추출·도면 보정 기술을 재현한 것이 아니다.
합성 데이터만 사용하며 회사·고객 자료는 포함하지 않는다. Unity 엔진 사용 경험을
OpenGL 직접 개발 경험으로 표현하지 않는다.

## 문서

**[`docs/README.md`](docs/README.md) 가 전체 인덱스다.**

| 폴더 | 내용 |
|---|---|
| [`docs/study/`](docs/study/) | 개념·코드·수식 해설 (읽는 것) |
| [`docs/manual-tests/`](docs/manual-tests/) | Unity Editor 조작 절차와 판정 체크리스트 (손으로 하는 것) |
| [`docs/records/`](docs/records/) | 실제 실행 결과 기록 |
| [`docs/plan/`](docs/plan/README.md) | 계획서 v1.1(기준선)과 의사결정 기록 |
