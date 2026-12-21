# Project Decoding v0.13 개발 및 검증 기록

2026-12-21 · [Notion 기획서 v0.13](https://app.notion.com/p/43da373d62b381c7a553da12b922ac2e) · Windows x64

## Unity에서 실행하기

Unity 6000.7.1f1 LTS에서 이 저장소의 루트를 엽니다. Project 창에서 [Assets/PhantomThief/Scenes/Museum.unity](../../Assets/PhantomThief/Scenes/Museum.unity)를 더블클릭한 다음 **Play**를 누릅니다. 도입에서 **시작**을 선택하고 Game 창을 활성화한 채 조작합니다. Inspector에서 추가로 배치하거나 연결할 항목은 없습니다.

- 기존 전용 씬과 카메라, Museum 오브젝트를 유지했습니다. 데이터 에셋의 GUID를 유지해 `MuseumGame.stageData`가 [Stages-v0.13.json](../../Assets/PhantomThief/Data/Stages-v0.13.json)을 참조합니다. 기획서의 첨부 JSON과 내용을 대조했습니다.
- 에디터 리비전은 `d6f3d73be958`입니다. Built-in Render Pipeline 2D, uGUI 2.7.0, Input System 6.7.0과 Windows x64 Mono를 사용합니다. 한글은 시스템 글꼴에 의존합니다.
- `ProjectSettings/ProjectSettings.asset`의 게임 버전은 0.13입니다. 로컬에는 v0.13 개발 빌드(`Builds/v0.13/Test/`), 배포 빌드(`Builds/v0.13/Windows/`)와 배포용 ZIP(`Builds/PhantomThief-v0.13-Windows-x64.zip`)만 남겼습니다. 빌드와 ZIP은 Git에서 제외합니다.

## 구현 내역

아래 경로는 `Assets/PhantomThief/` 기준입니다.

| 파일 | 구현한 기능 |
| --- | --- |
| `Data/Stages-v0.13.json`, `Scripts/Model/StageBook.cs` | 다섯 잠금의 기록 30장, 자료 10건, 탐색 대상 8곳과 스테이지별 항목명을 읽습니다. 그림의 좌표와 다각형, 수첩 기록 여부도 검사합니다. |
| `Scripts/Model/GameSession.cs` | 도전 중인 잠금과 현재 보고 있는 장소를 구별합니다. 직접 읽은 자료만 보관합니다. 재방문은 진행 상태를 보존하고, 재시도와 새 게임은 각기 다른 범위를 초기화합니다. |
| `Scripts/MuseumGame.cs`, `Scripts/UI/PuzzleView.cs`, `StoryView.cs` | 도입, 조사, 해독, 결과, 엔딩 패널을 전환합니다. 해독 중에만 숫자, 좌우 방향키와 Backspace가 작동합니다. 마지막 잠금이 열리면 2.4초 후 엔딩을 표시합니다. |
| `Scripts/UI/MuseumOverlay.cs`, `Notebook.cs`, `FieldGuide.cs`, `MuseumUI.cs` | 개별 자료 열람, 수첩 두 탭, 처음 한 번 자동으로 열리는 매뉴얼, 이전 장소 목록과 배경 입력 차단을 구현했습니다. |
| `Scripts/UI/ExplorationView.cs`, `ExploreRegion.cs` | 416×294 그림과 클릭 영역을 같은 비율로 확대합니다. 지침서·장부·밀랍에는 다각형을 적용했습니다. 클릭 또는 Tab·Enter로 한 물건만 열고 Esc로 상세 → 탐색 → 조사 순으로 닫습니다. |
| `Scripts/UI/RecordCard.cs`, `MarkGrid.cs` | 조사할 때 기록 선택과 의심 표시를 구분합니다. 해독할 때는 현재 자리의 표식만 표시합니다. 숫자별로 빗금을 그을 수 있으며 현재 자리만 지울 수 있습니다. 계산 결과는 자동으로 표시하지 않습니다. |
| `Scripts/Art/DeviceArt.cs` | 당직 창구, 보안 데스크, 도장 세 개가 찍힌 밀랍, 크레인과 절차판이 있는 천창을 그립니다. 루비 획득 후 다시 보는 금고와 케이스는 비어 있습니다. |
| `Editor/ModelTests.cs`, `Editor/MuseumBuild.cs`, `Scripts/Testing/Playthrough.cs` | 데이터와 진행 규칙, 씬의 데이터 연결, Play 모드 및 Windows 자동 진행을 검사합니다. |

도입과 엔딩의 괴도, 장치의 잠금 전후와 확대 장면은 기획서 시안을 참고해 Unity에서 기본 도형으로 그린 프로토타입입니다. 외부 원화 없이 플레이할 수 있습니다. 게임 종료 후의 영구 저장은 기획 범위에서 제외됐습니다.

![모니터와 지침서, 인계 대장을 각각 열 수 있는 보안 데스크](../Images/Desk.png)

## 스테이지별 추리

1. 정문에서 관장이 적어 둔 승인 창구와 마감 표시판의 서명 간격, 열쇠 인계 규정을 대조합니다.
2. 보물방의 모니터 왼쪽에는 출입 로그가, 오른쪽에는 복도 CCTV가 있습니다. 두 자료에서 시간 간격과 서명 순서를 각각 확인합니다.
3. 보물 금고에서는 밀랍과 카드의 도장 모양과 개수를 맞춥니다. 밀랍은 확대할 수 있고, 수첩에는 기록되지 않습니다.
4. 케이스에서는 인계 시각보다 빠른 승인서를 걸러 내고 인계서와 수령증의 번호를 비교합니다. 탐색 버튼은 없습니다.
5. 천창에서는 절차판의 순서와 반출 시각을 대조합니다. 절차판은 A → C → B 순서로 읽고, 카드는 어떤 순서로든 고를 수 있습니다.

![도장의 모양과 개수를 비교하는 보물 금고](../Images/Vault.png)

![크레인 옆 절차판과 반출 시각이 적힌 카드](../Images/Roof.png)

## 검증 결과

| 검사 | 확인한 동작 | 결과 |
| --- | --- | --- |
| 데이터 | 40개 조합 모두 네 자리로 읽히고 단서에 맞는 조합은 단계별로 하나입니다. 조사 자료 6건의 열람 경로 64개와 천창 카드 선택 순서 6가지를 검사했습니다. | 통과 |
| Unity 컴파일 및 빌드 | 등록 씬, 카메라, 데이터 참조와 컴파일을 확인했습니다. 개발용·배포용 Windows 빌드 보고서 모두 오류 0건, 경고 0건입니다. | 통과 |
| 도입부터 엔딩 | 에디터 Play 모드와 두 해상도의 개발 빌드에서 정문부터 천창까지 두 번씩 진행했습니다. | 통과 |
| 재방문 | 케이스에서 두 자리 입력 후 보물방 입구와 정문에서 누락된 자료를 읽었습니다. 세 번째 자리로 복귀한 뒤 입력값, 빗금, 오답 메시지와 남은 기회를 확인했습니다. | 통과 |
| 재도전 | 정문, 케이스와 천창에서 실패 후 재시도했습니다. 기회 3회, 자료·매뉴얼 이력과 의심 표시 유지, 루비 상태를 검사했습니다. | 통과 |
| 새 게임 | 엔딩에서 초기화한 뒤 매뉴얼을 먼저 읽고 빈 조사 수첩으로 재방문 없이 다시 탈출했습니다. | 통과 |
| 배포본 | 일반 빌드를 실행해 도입 화면과 시작 버튼을 확인했습니다. 테스트 코드를 제외한 배포본 ZIP의 169개 파일을 모두 읽고 원본 크기와 대조했습니다. | 통과 |

### 기획서 06의 플레이 체크리스트

35개 중 34개는 기재된 조건을 통과했습니다. 새 게임의 작전 자료 수는 체크리스트에 3건으로 적혀 있으나 기획서 본문과 첨부 데이터의 `briefing`에 따라 관장 수첩 사본과 박물관 보안 매뉴얼 2건으로 검사했습니다. 시작 시 조사 수첩은 비어 있고 미발견 자료를 표시하지 않습니다.

| 분류 | 검사한 항목 | 결과 |
| --- | --- | --- |
| 탐색과 수첩 | 초기 자료, 빈 곳과 여백, 당직 창구 2곳, 보안 데스크 4곳, 출처와 중복 방지, 밀랍과 절차판 확대, 케이스의 단서 노출 방지, 배경 입력 차단 | 7개 통과, 1개 본문 기준 통과 |
| 재방문과 복귀 | 통과한 곳만 표시, 장부 재조사, 해독 상태 보존, 빈 케이스와 중복 보상 방지, 재시도·새 게임 초기화 | 5개 통과 |
| 화면 전환과 매뉴얼 | 현장 입력 차단, 세 장 선택 후 수동 전환, 첫 안내, 선열람, 두 화면에서 재열람과 입력 차단, 오답 조합과 교체 | 6개 통과 |
| 후반부 단서 대조 | 지침서 없이 도장 확인, 수첩 없이 위조 승인서 판별, 절차판과 카드 행의 순서 및 선택 순서 독립성 | 3개 통과 |
| 수동 해독과 제출 | 첫 자리 표식과 개별 빗금, 자리 이동과 지우기, 제출 조건, 기록만 틀린 경우와 숫자만 틀린 경우 | 5개 통과 |
| 마지막 기회와 재도전 | 보물방 마지막 기회 성공, 케이스와 천창 재도전의 루비 소지 차이, 실패 화면 잠금 | 4개 통과 |
| 탈출과 화면 | 첫 자리 0과 자동 엔딩, 연속 제출 차단, 처음부터, 두 해상도의 한글과 버튼 | 4개 통과 |

자동 진행은 uGUI 클릭 판정과 가상 키보드를 사용했습니다. 배치 에디터는 640×480에서 실행했습니다. Windows 개발 빌드는 1280×720, 1920×1080에서 각각 화면 50장을 캡처했고 주요 장면을 육안으로 확인했습니다. 사람을 대상으로 한 난이도 평가는 진행하지 않았습니다.

첫 Windows 검사에서 화면 캡처 직후 다음 탐색창의 버튼을 그리기 전에 클릭 판정을 시도했습니다. 캡처 후 다음 프레임에서 진행하도록 테스트를 수정했습니다. 절차판의 글자 대비도 높이고 두 해상도에서 재검사했습니다. Direct3D 12 정보 큐 조회 진단 메시지가 있었으나 두 해상도에서 렌더링과 자동 플레이가 완료됐습니다.

## 재현 방법

모델만 검사하려면 에디터에서 **Phantom Thief → Run Model Tests**를 선택합니다. 전체 검사는 프로젝트를 에디터에서 닫은 뒤 루트에서 PowerShell로 실행합니다. Play 모드 검사는 종료 시점을 테스트가 제어하므로 `-quit`을 생략합니다.

```powershell
$editor = Join-Path $env:LOCALAPPDATA 'Unity\Hub\Editor\6000.7.1f1\Editor\Unity.exe'
New-Item -ItemType Directory -Force -Path 'Logs' | Out-Null
& $editor -batchmode -nographics -projectPath $PWD.Path -buildTarget Win64 -executeMethod PhantomThief.MuseumBuild.PlayMode -museumTest -logFile "$PWD\Logs\PlayMode.log" | Out-Null
if ($LASTEXITCODE -ne 0) { throw "Play Mode failed" }

foreach ($mode in 'Development','Windows') {
    & $editor -batchmode -nographics -quit -projectPath $PWD.Path -buildTarget Win64 -executeMethod "PhantomThief.MuseumBuild.$mode" -logFile "$PWD\Logs\$mode.log" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "$mode build failed" }
}
foreach ($height in 720,1080) {
    $width = [int]($height * 16 / 9)
    $out = Join-Path $PWD.Path "Logs\v13final$height"
    New-Item -ItemType Directory -Force -Path $out | Out-Null
    & '.\Builds\v0.13\Test\PhantomThief.exe' -screen-width $width -screen-height $height -screen-fullscreen 0 -museumTest -museumOutput $out -logFile "$out\run.log" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Playthrough failed at $height" }
}
```

`MUSEUM_PLAYTEST`는 개발용 플레이어에만 지정합니다. 이번 검증의 로컬 로그는 `Logs/v13Play1.log`, `Logs/v13final720Build.log`, `Logs/v13Windows.log`, `Logs/v13final720/run.log`, `Logs/v13final1080/run.log`에 있습니다. 화면 캡처에는 풀이가 포함돼 있어 정답을 드러내지 않는 예시만 문서에 넣었습니다.
