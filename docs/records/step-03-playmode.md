# STEP 03 PlayMode 통합 검증 결과

MT-03 의 수동 절차 대부분을 PlayMode 테스트로 옮겨 실행한 결과다.

| 항목 | 값 |
|---|---|
| 실행 일시 | 2026-12-06 |
| Unity | 6000.3.30f1 (6.3 LTS) |
| 명령 | `-batchmode -runTests -testPlatform PlayMode` |
| 그래픽스 | **Metal** (`-nographics` 를 빼면 배치모드에서도 디바이스가 올라온다) |
| 프로세스 종료 코드 | `0` |
| 컴파일 | 오류 0 |
| 테스트 | **15 / 15 PASS**, failed 0, skipped 0 |
| 원본 결과 | [`playmode-results-step03.xml`](playmode-results-step03.xml) |

같은 커밋에서 EditMode 도 다시 돌렸다: **80 / 80 PASS**
([`editmode-results-step03.xml`](editmode-results-step03.xml)).

---

## 1. 통과한 테스트

### 씬 배선

| 테스트 | 확인한 것 |
|---|---|
| `Scene_HasRequiredComponents` | `ScanSceneController`·`AnalysisController`·`PointCloudRenderer`·`AnalysisHud` 가 씬에 존재 |
| `SerializedReferences_AreAllWired` | `[SerializeField]` 7개를 리플렉션으로 읽어 **`None` 이 하나도 없음**을 확인 |
| `Scene_StartsWithGeneratedPoints` | 기본 1,000점, Mesh 정점 수도 1,000 |
| `Scene_StartsWithNoAnalysisResult` | 시작 시 결과 없음, 실행 중 아님 |

`SerializedReferences_AreAllWired` 는 Inspector 연결이 풀리는 회귀를 **영구적으로** 막는다.
연결이 풀리면 기능이 예외 없이 조용히 죽기 때문에, 사람 눈보다 테스트가 낫다.

### 분석 결과

| 테스트 | 확인한 것 |
|---|---|
| `Sequential_ProducesExpectedStatistics` | 1,000점에서 mean=2.812, max=12.973, pass/near/fail=700/150/150 |
| `SequentialAndParallel_AgreeInPlayMode` | Unity 통합 경로에서도 mean·max **비트 단위 일치**, 개수 일치 |
| `Analysis_DoesNotThrowOnMainThread` | `LastError` 가 비어 있음 = `await` 가 메인 스레드로 복귀함 |
| `Analysis_WorksAt100kPoints` | 10만점 mean=2.825, fail=15,000, 순차/병렬 평균 비트 일치 |
| `DuplicateRun_IsIgnoredWithoutError` | 10만점에서 `Run` 을 연속 두 번 호출해도 에러 없음 |

기대 수치는 Core 를 단독 실행해 미리 산출한 값이다. 시드 `20261206` 고정이라 결정적이다.

### 색상 반영 — GPU 로 올라갈 데이터 검증

| 테스트 | 확인한 것 |
|---|---|
| `Analysis_WritesClassificationColorsToMesh` | `mesh.colors32` 를 되읽어 길이 = 점 수, 쓰인 색 **정확히 3종**, 색별 개수 = **700/150/150** |
| `ColorIndices_MatchClassificationPerPoint` | 같은 판정을 받은 모든 점이 같은 색인지 **전수 검사** — 인덱스 대응이 섞이면 실패 |
| `Analysis_DoesNotMoveVertices` | 재채색 전후 정점 좌표가 전부 동일 |

개수만 맞고 순서가 섞인 경우를 두 번째 테스트가 잡는다.
세 번째는 **Vertex Color 를 쓰는 이유 자체**를 테스트로 고정한 것이다.

### 공차 변경

| 테스트 | 확인한 것 |
|---|---|
| `Regenerate_InvalidatesPreviousResult` | 점 개수를 바꾸면 `LastResult` 가 `null` 로 초기화됨 |
| `SetTolerance_ReclassifiesWithoutRecomputing` | 공차를 1mm 로 바꿔도 거리 배열이 `ReferenceEquals` 로 동일 — 재계산하지 않음 |

---

## 2. 스크린샷 자동 캡처

`Capture_And_VerifyRenderedPixels_100k`

`ScreenCapture.CaptureScreenshot` 은 배치모드에서 **파일을 만들지 못했다** (실측 확인).
화면에 제시되는 백버퍼가 없기 때문이다. 대신 카메라를 `RenderTexture` 로 렌더하고
`ReadPixels` 로 되읽었다. 같은 Metal 렌더 경로를 타면서 픽셀을 검사할 수 있다.

| 측정값 | 결과 |
|---|---|
| 해상도 | 1920 × 1080 |
| 채택 각도 | yaw **150°** (360° 를 15° 간격으로 훑어 선택) |
| 배경색 | RGBA(105, 97, 92, 255) |
| 그려진 픽셀 | **946,040** / 2,073,600 (45.62%) |
| 초록 (Pass) | 932,403 |
| 주황 (NearLimit) | 1,709 |
| 빨강 (Fail) | 2,623 |
| 저장 파일 | `screenshots/03-deviation-analysis-100k.png` (175,458 bytes) |

### 이 수치가 증명하는 것

- **점군이 실제로 래스터화된다.** 배경이 아닌 픽셀이 94만 개다
- **PSIZE 점 크기가 살아 있다.** 10만 점이 94만 픽셀을 덮었다 = 점 하나가 1픽셀보다 크다
- **세 판정 색이 모두 화면에 나타난다**
- **색상 매핑이 뒤집히지 않았다.** Pass 가 70% 이므로 초록이 압도적이어야 하고, 실제로 그렇다
- **MT-01 의 '거대한 사각형' 회귀가 없다.** 그때는 화면이 거의 전부 덮였다.
  45.62% 는 화면 대비 적정 비율이고, 테스트가 95% 를 상한으로 막고 있다

### 각도를 훑은 이유

설계 원통이 불투명해서 가까운 쪽 절반만 보인다. 처음에 yaw=210° 로 고정했더니
**빨강 픽셀이 0** 이었다 — 결함이 원통 뒤에 있었다. 각도를 추측하는 대신
360° 를 훑어 세 색이 함께 보이는 각도를 고르게 바꿨다.

주황(각도 30~60°)과 빨강(180~240°)은 약 165° 떨어져 있어 **한 화면에 둘 다 정면으로
담는 것은 기하학적으로 불가능하다.** yaw=150° 는 그 제약 아래의 타협점이다.

---

## 3. 이 검증이 증명하지 못하는 것

배치모드에는 **창도 마우스도 없다.** 다음은 여전히 사람이 봐야 한다
(MT-03 E절, 약 3분):

| 항목 | 왜 자동화 불가 |
|---|---|
| HUD 가 실제로 그려지는가 | IMGUI 는 `OnGUI` 로 화면에 직접 그려서 카메라 렌더 결과에 포함되지 않는다 |
| 버튼 클릭이 `Run` 에 연결됐는가 | 테스트는 `analysis.Run(...)` 을 코드로 부른다. 버튼 경로는 거치지 않는다 |
| 마우스 드래그·스크롤·키보드 | 레거시 Input Manager 는 배치모드에서 입력 이벤트를 받지 못한다 |
| 스크린샷 구도가 좋은가 | 미적 판단 |
| `Warn Factor` 가 슬라이더로 보이는가 | Inspector 렌더링 |

**"픽셀이 올바르다"와 "사람이 보기에 제대로다"는 다르다.** 전자만 통과로 적는다.

---

## 4. 성능에 대해

이 실행에서 성능 수치를 얻었지만 **쓰지 않는다.**
테스트 환경은 워밍업도 반복도 없고, 배치모드 부하도 섞여 있다.
성능표에 들어갈 숫자는 STEP 04 에서 워밍업 + 5회 이상 반복의 중앙값으로 따로 측정한다.
