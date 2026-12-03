# 환경 점검 기록

실제로 실행한 명령과 그 출력만 기록한다. 미실행 항목은 **미검증**으로 남긴다.

---

## 1. 하드웨어 / OS (확인 완료 · 2026-12-03)

| 항목 | 명령 | 결과 |
|---|---|---|
| macOS | `sw_vers` | **15.7.3** (build 24G419) |
| 아키텍처 | `uname -m` | **`arm64`** (Apple Silicon) |
| 여유 디스크 | `df -h .` | 696 GB → 설치 후 약 749 GB 표시 |
| Git | `git --version` | 2.39.5 (Apple Git-154) |

## 2. 도구 (설치 완료 · 2026-12-03 ~ 12-04)

| 도구 | 버전 / 경로 | 비고 |
|---|---|---|
| **Unity Hub** | `/Applications/Unity Hub.app` | 서명 검증됨 (Unity Technologies SF, 9QW8UQUTAA) |
| **Unity Editor** | **6.3 LTS (6000.3.30f1)** · Apple Silicon | ✅ LTS. 지원 2027년 12월까지 |
| Unity CLI | 1.3.0 · `~/.unity/bin/unity` | SHA256 검증됨. 새 Hub가 CLI 명령을 위임하는 구조라 함께 설치. **미실행** |
| VS Code | 설치됨 (이 세션이 VS Code에서 동작) | `code` CLI는 PATH 미등록 |
| .NET SDK | 10.0.302 | **이 프로젝트에서 사용하지 않음.** Unity가 자체 C# 컴파일러/런타임 보유 |
| Blender | 미설치 | 불필요. 원통은 Unity 기본 형상 사용 |

### 설치하지 않은 Unity 모듈 (의도적)

| 모듈 | 이유 |
|---|---|
| Visual Studio Code | VS Code 이미 보유. 중복 설치 방지 |
| Android / iOS / tvOS / visionOS / Linux Build Support | 프로젝트와 무관. 약 5GB 절약 |
| Mac Build Support (IL2CPP) | `.app` 빌드는 계획서 v1.1에서 선택(P3). **필요 시 Hub에서 나중에 추가 가능** |
| Documentation | 웹 문서가 더 최신 |
| 언어 팩 (한국어) | ⚠️ 메뉴가 한글이 되면 계획서/문서의 메뉴 경로와 불일치. 영어 유지 |

### 버전 선택 경위

Hub 설정 가이드가 **Unity 6.6 (6000.6.12f1)** 을 자동 선택했으나 취소하고 **6.3 LTS**로 변경했다.
6.6은 Supported Update 릴리스이고 **LTS가 아니다**(다음 LTS인 6.7은 2026년 말 예정, 미출시).
주말 단기 개발에서 엔진 리그레션과 내 코드 문제를 구분할 시간이 없으므로 LTS를 선택했다.

---

## 3. 검증 진행 상황

커맨드라인(batchmode)으로 실행한 결과는 [`step-01-automated.md`](step-01-automated.md) 참조.

- [x] 프로젝트 생성 및 `ProjectVersion.txt` = `6000.3.30f1` 확인
- [x] 라이선스 — batchmode 동작 확인됨
- [x] Test Framework 패키지 추가 (1.4.2)
- [x] **C# 코드 컴파일 성공** — error CS 0건
- [x] **EditMode 테스트 2/2 PASS**
- [x] 셰이더의 GPU 컴파일 — 정상
- [x] `InspectionScene.unity` 생성 및 Play
- [x] **100점 Points + Vertex Color Metal 스모크 테스트** ✅ PASS
- [x] 렌더링 방식 결정 → **Points + PSIZE**

절차: [`manual-tests/MT-01`](../manual-tests/MT-01-point-render-smoke-test.md)

---

## 4. 스모크 테스트 판정 결과

**✅ PASS.** 전체 기록: [`MT-01-result.md`](MT-01-result.md)

| 항목 | 결과 |
|---|---|
| 실행 일시 | 2026-12-04 06:57 |
| `SystemInfo.graphicsDeviceType` | **Metal** |
| GPU | **Apple M2 Max** |
| 100점 Game View 가시성 | ✅ 10×10 격자 |
| 세 색상 구분 | ✅ 녹색 / 주황 / 빨강 |
| 카메라 이동 후 가시성 | ✅ |
| Console 오류 | 0건 |
| Points 검증 소요 시간 | 약 15분 |
| **최종 채택 방식** | **`MeshTopology.Points` + `PSIZE`** |
| 채택 이유 | Metal에서 `PSIZE`로 점 크기 제어가 동작함을 실측 확인. Quad 대비 정점 1/4, 빌보드 계산 불필요 |

## 5. 일정 영향

STEP 01은 12/3(목) 과제였으나 Unity 설치가 12/4(금)로 넘어갔다.
**2026-12-04 07:00 기준 STEP 01 완료.** 설치부터 스모크 테스트 통과까지 하루 지연으로 흡수했다.
다음은 STEP 02(원통 Transform, 합성 점군 생성, 카메라 조작)이며 같은 날 수행해야 한다.
