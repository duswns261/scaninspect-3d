# STEP 01 — 자동 검증 결과 (2026-12-04)

커맨드라인(batchmode)으로 **실제 실행한** 결과만 기록한다.
사람 눈으로 봐야 하는 항목은 [`manual-tests/MT-01`](../manual-tests/MT-01-point-render-smoke-test.md)에 따로 있다.

## 실행 환경

| 항목 | 값 |
|---|---|
| Unity Editor | `6000.3.30f1` (Apple Silicon) |
| 실행 방식 | `Unity -batchmode -projectPath ... -runTests` |
| Render Pipeline | Built-In (Render Pipeline Asset 미지정 = 기본값) |
| 라이선스 | batchmode 동작 확인됨 |

## 1. 프로젝트 생성 ✅

빈 프로젝트로 생성했다. **Unity 6.3에는 "3D (Built-In Render Pipeline)" 템플릿이 없다.**
내장 템플릿은 `Universal 2D` / `3D URP` / `3D HDRP` 세 개뿐이다.
Built-In은 "Render Pipeline Asset이 지정되지 않은 상태"이므로,
템플릿 없이 생성하는 것이 URP 템플릿에서 URP를 제거하는 것보다 깔끔하다.

생성 결과: `ProjectSettings/`, `Packages/`, `Library/`, 기존 `Assets/`에 `.meta` 자동 생성.

`ProjectSettings/ProjectVersion.txt`:
```
m_EditorVersion: 6000.3.30f1
m_EditorVersionWithRevision: 6000.3.30f1 (2fdaaa454674)
```

> 최초 `-createProject` 직후에는 `UnknownUnityVersion`으로 기록됐으나
> 재임포트에서 정상 값으로 채워졌다.

## 2. 패키지 추가 ✅

빈 프로젝트의 기본 manifest에는 Test Framework가 없어 **최초 컴파일이 실패**했다.

```
CoreAssemblyWiringTests.cs(3,7): error CS0246:
  The type or namespace name 'NUnit' could not be found
```

버전은 추측하지 않고, 같은 Editor에 내장된 URP 템플릿의 manifest에서 가져왔다.

| 패키지 | 버전 | 용도 |
|---|---|---|
| `com.unity.test-framework` | 1.4.2 | NUnit EditMode 테스트 |
| `com.unity.ide.visualstudio` | 2.0.22 | VS Code 연동 |
| `com.unity.ugui` | 2.0.0 | Canvas + TextMeshPro (STEP 03 HUD 대비 선반영) |

## 2-1. 패키지 정리 ✅

Editor GUI로 프로젝트를 처음 열자 Unity가 **기본 패키지 세트를 자동으로 추가**했다
(CLI로 넣은 3개 → 13개). 그중 `com.unity.purchasing 4.15.1`이 Package Manager에
deprecated 경고를 띄웠다(Unity IAP 4는 2026-06-08 지원 종료).

경고 자체는 컴파일이나 실행을 막지 않지만, **이 프로젝트와 무관한 패키지 10개**를 제거했다.
Console을 깨끗하게 유지해야 진짜 문제가 눈에 띄고, 저장소에 인앱 결제 패키지가
들어 있을 이유가 없다.

제거: `purchasing`, `analytics`, `collab-proxy`, `timeline`, `ai.navigation`,
`multiplayer.center`, `2d.sprite`, `2d.tilemap`, `ide.rider`, `xr.legacyinputhelpers`

최종 구성:

| 패키지 | 버전 | 용도 |
|---|---|---|
| `com.unity.test-framework` | **1.6.0** | NUnit EditMode 테스트 |
| `com.unity.ide.visualstudio` | **2.0.26** | VS Code 연동 |
| `com.unity.ugui` | 2.0.0 | Canvas + TextMeshPro (STEP 03 HUD) |
| `com.unity.modules.*` | 34개 | 엔진 내장 모듈. 제거 대상 아님 |

> 버전이 CLI 설치 시점(1.4.2 / 2.0.22)보다 올라갔다. Editor가 자기 버전에 맞게 갱신한 것이며,
> 갱신 후에도 테스트는 그대로 통과했다.

정리 후 재임포트 로그: `purchasing` 0건, `deprecated` 0건, `error CS` 0건.

## 3. 컴파일 ✅

```
error CS: 0건
exit code: 0
```

컴파일이 검증된 항목:

- `ScanInspect3D.Core.asmdef` (`noEngineReferences: true`)
- `ScanInspect3D.Runtime.asmdef` (Core 참조)
- `ScanInspect3D.Tests.EditMode.asmdef` (Core + NUnit 참조)
- `CoreAssemblyMarker.cs`, `PointRenderSmokeTest.cs`, `CoreAssemblyWiringTests.cs`

## 4. EditMode 테스트 ✅ 2/2 PASS

```
total=2  passed=2  failed=0  skipped=0  result=Passed  duration=0.0187s
```

| 테스트 | 결과 | 시간 |
|---|---|---|
| `CoreAssembly_DoesNotReference_UnityEngine` | **Passed** | 0.0056s |
| `TestAssembly_CanReference_CoreAssembly` | **Passed** | 0.0014s |

원본 결과: [`editmode-results-2026-12-04.xml`](editmode-results-2026-12-04.xml)

첫 번째 테스트의 통과는 **Core 어셈블리가 `UnityEngine`/`UnityEditor`를 전혀 참조하지 않은 채
빌드됐다**는 의미다. Core/Runtime 분리가 문서상의 약속이 아니라 빌드와 테스트로 강제된다.

---

## ⬜ 아직 검증되지 않은 것

batchmode에는 화면이 없으므로 아래는 **사람이 직접 봐야 한다.**

- [ ] 셰이더가 GPU에서 실제로 컴파일되는가 (Material 생성 시 확인)
- [x] ~~`GraphicsDeviceType`이 Metal인가~~ → Editor 타이틀바에 `<Metal>` 표시 확인 (2026-12-04)
- [ ] **Game View에서 점 100개가 보이는가**
- [ ] 세 색상(🟢🟠🔴)이 구분되는가
- [ ] 카메라 이동 후에도 보이는가
- [ ] Points / Quad 중 무엇을 채택할 것인가

→ [`manual-tests/MT-01`](../manual-tests/MT-01-point-render-smoke-test.md) B 섹션부터 수행.
