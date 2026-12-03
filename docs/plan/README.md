# 계획 문서

| 파일 | 상태 |
|---|---|
| `ScanInspect3D_Weekend_Plan_v1.1.md` | **구현 기준선(baseline).** 모든 구현·검증은 이 문서를 따른다. |
| `ScanInspect3D_Weekend_Plan.md` | v1.0. v1.1로 대체됨. 이력 보관용. |
| `ScanInspect3D_Project_Rationale.md` | **의사결정 기록 · 로컬 전용(저장소 미포함).** 왜 이 프로젝트를 하는지, Level 1~5 성공 기준, 어디서 멈출지. 개인적인 내용이 포함되어 `.gitignore`로 제외했다. 범위가 흔들릴 때 로컬에서 읽는다. |
| `*.docx` / `*.html` | 위 문서들의 배포용 사본. 내용 수정은 `.md` 쪽에서 한다. |

v1.1이 v1.0의 상위 집합이며, 주제·엔진·Core/Runtime/Tests 구조는 동일하다.
주요 개정: 주황(경계 근접) 전용 구간 추가, 목요일 Metal 100점 스모크 테스트 우선화,
원통 Transform 기준 명시, 순차/병렬 비트 단위 비교, `.app`·영상 선택화.

이전 주제였던 PlantView 3D 계획은 상위 폴더의 `../../../PlantView3D/` 에 그대로 남아 있으며
이 프로젝트와 혼용하지 않는다.
