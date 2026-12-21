# Project Decoding v1.0.1 개발 및 검증 기록

2026-12-21 · [Notion 기획서 v0.14](https://app.notion.com/p/43da373d62b381c7a553da12b922ac2e) · Windows x64

## Unity에서 실행하기

Unity 6000.7.1f1 LTS에서 이 저장소의 루트를 엽니다. Project 창에서 [Assets/PhantomThief/Scenes/Museum.unity](../../Assets/PhantomThief/Scenes/Museum.unity)를 더블클릭한 다음 **Play**를 누릅니다. Game 창에서 **해독 훈련** 또는 Enter로 지붕 위에서 연습을 시작합니다. **바로 잠입**을 선택하면 정문으로 갑니다. Inspector에서 추가로 배치하거나 연결할 항목은 없습니다.

- 기존 전용 씬과 카메라, Museum 오브젝트를 유지했습니다. 데이터 에셋의 GUID를 유지해 `MuseumGame.stageData`가 [Stages-v0.13.json](../../Assets/PhantomThief/Data/Stages-v0.13.json)을 참조합니다. 기획서 05절에 따라 v0.13의 다섯 잠금과 정답을 유지하고, 훈련과 수첩이 같은 `guide.example`과 `guide.result`를 사용합니다. 이전 버전의 `guide.trigger`는 사용하지 않습니다.
- 에디터 리비전은 `d6f3d73be958`입니다. Built-in Render Pipeline 2D, uGUI 2.7.0, Input System 6.7.0과 Windows x64 Mono를 사용합니다. 한글은 시스템 글꼴에 의존합니다.
- 게임 버전은 1.0.1입니다. Unity의 `PlayerSettings.bundleVersion`에서 빌드 경로를 정하고, 예고장 오른쪽 아래에 `Application.version`을 표시합니다. `Builds/v1.0.1/Test/`는 개발 빌드, `Builds/v1.0.1/Windows/`는 배포 빌드입니다. 배포용 ZIP은 `Builds/PhantomThief-v1.0.1-Windows-x64.zip`입니다. 빌드와 ZIP은 Git에서 제외합니다.

## 구현 내역

아래 경로는 `Assets/PhantomThief/` 기준입니다.

| 파일 | 구현한 기능 |
| --- | --- |
| `Data/Stages-v0.13.json`, `Scripts/Model/StageBook.cs` | 다섯 잠금의 기록 30장, 자료 10건, 탐색 대상 8곳과 스테이지별 항목명을 읽습니다. 그림의 좌표와 다각형, 수첩 기록 여부도 검사합니다. |
| `Scripts/Model/TrainingSession.cs`, `Scripts/UI/TrainingView.cs` | 예고장과 정문 사이에 선택형 훈련 패널을 연결했습니다. 한 자리 입력, 첫 쌍 강조, 빗금, 두 단계의 오답 힌트와 자물쇠 열림을 처리합니다. |
| `Scripts/Model/GameSession.cs` | 도전 중인 잠금과 현재 보고 있는 장소를 구별합니다. 직접 읽은 자료만 보관합니다. 재방문은 진행 상태를 보존하고, 재시도와 새 게임은 각기 다른 범위를 초기화합니다. |
| `Scripts/MuseumGame.cs`, `Scripts/UI/PuzzleView.cs`, `StoryView.cs` | 도입, 훈련, 조사, 해독, 결과, 엔딩 패널을 전환합니다. 훈련에서는 숫자와 Backspace, Enter를 받습니다. 본편에서는 해독할 때만 숫자, 방향키와 Backspace가 작동합니다. 마지막 잠금이 열리면 2.4초 후 엔딩을 표시합니다. |
| `Scripts/UI/MuseumOverlay.cs`, `Notebook.cs`, `FieldGuide.cs`, `MuseumUI.cs` | 개별 자료 열람, 수첩 두 탭, 수첩에서 직접 여는 매뉴얼, 이전 장소 목록과 배경 입력 차단을 구현했습니다. |
| `Scripts/UI/ExplorationView.cs`, `ExploreRegion.cs` | 416×294 그림과 클릭 영역을 같은 비율로 확대합니다. 지침서·장부·밀랍에는 다각형을 적용했습니다. 클릭 또는 Tab·Enter로 한 물건만 열고 Esc로 상세 → 탐색 → 조사 순으로 닫습니다. |
| `Scripts/UI/RecordCard.cs`, `MarkGrid.cs` | 조사할 때 기록 선택과 소거 표시를 구분합니다. 해독할 때는 현재 자리의 표식만 표시합니다. 숫자별로 빗금을 그을 수 있으며 현재 자리만 지울 수 있습니다. 계산 결과는 자동으로 표시하지 않습니다. |
| `Scripts/Art/DeviceArt.cs` | 연습 자물쇠의 잠김과 열림, 당직 창구, 보안 데스크, 밀랍과 천창을 그립니다. 루비 획득 후 다시 보는 금고와 케이스는 비어 있습니다. |
| `Editor/ModelTests.cs`, `Editor/MuseumBuild.cs`, `Scripts/Testing/Playthrough.cs` | 데이터와 진행 규칙, 씬의 데이터 연결, Play 모드 및 Windows 자동 진행을 검사합니다. |

도입과 엔딩의 괴도, 훈련용 자물쇠와 박물관 맞은편 지붕, 장치의 잠금 전후와 확대 장면은 기획서 시안을 참고해 Unity에서 기본 도형으로 그린 프로토타입입니다. 외부 원화 없이 플레이할 수 있습니다. 게임 종료 후의 영구 저장은 기획 범위에서 제외됐습니다.

![모니터와 지침서, 인계 대장을 각각 열 수 있는 보안 데스크](../Images/Desk.png)

## 잠입 전 해독 훈련

![예고장에서 해독 훈련을 선택한 직후의 화면](../Images/Training.png)

처음에는 A와 B의 8만 강조합니다. 빗금은 자유롭게 긋고 지울 수 있고, 메모 없이도 제출할 수 있습니다. 오답을 내면 숫자만 지웁니다. 시도 횟수와 시간에는 제한이 없습니다. **잠입 시작** 또는 **바로 잠입**을 누르면 연습 상태가 사라지고 정문에서 기회 3회로 시작합니다. 본편에서 훈련은 이전 장소 목록에 나타나지 않습니다.

## 스테이지별 추리

1. 정문에서 관장이 적어 둔 승인 창구와 마감 표시판의 서명 간격, 열쇠 인계 규정을 대조합니다.
2. 보물방의 모니터 왼쪽에는 출입 로그가, 오른쪽에는 복도 CCTV가 있습니다. 두 자료에서 시간 간격과 서명 순서를 각각 확인합니다.
3. 보물 금고에서는 밀랍과 카드의 도장 모양과 개수를 맞춥니다. 밀랍은 확대할 수 있고, 수첩에는 기록되지 않습니다.
4. 케이스에서는 인계 시각보다 빠른 승인서를 걸러 내고 인계서와 수령증의 번호를 비교합니다. 탐색 버튼은 없습니다.
5. 천창에서는 절차판의 순서와 반출 시각을 대조합니다. 절차판은 A → C → B 순서로 읽고, 카드는 어떤 순서로든 고를 수 있습니다.

![도장의 모양과 개수를 비교하는 보물 금고](../Images/Vault.png)

![크레인 옆 절차판과 반출 시각이 적힌 카드](../Images/Roof.png)

## 검증 결과

v1.0.1에서는 기록 대조 화면의 안내를 **빗금으로 소거 표시**로 바꿨습니다. 소거 표시는 메모로만 쓰이며 카드 선택과 제출 판정에 영향을 주지 않습니다. Windows 개발 빌드 두 해상도에서 표시와 진행을 확인했습니다.

| 검사 | 확인한 동작 | 결과 |
| --- | --- | --- |
| 데이터 | 40개 조합 모두 네 자리로 읽히고 단서에 맞는 조합은 단계별로 하나입니다. 조사 자료 6건의 열람 경로 64개와 천창 카드 선택 순서 6가지를 검사했습니다. | 통과 |
| Unity 컴파일 및 빌드 | 등록 씬, 카메라, 데이터 참조와 컴파일을 확인했습니다. 개발용·배포용 Windows 빌드 보고서 모두 오류 0건, 경고 0건입니다. | 통과 |
| 도입부터 엔딩 | 에디터 Play 모드와 두 해상도의 개발 빌드에서 네 경로로 각각 정문부터 천창까지 진행했습니다. 훈련에서 빗금을 긋고 성공, 빗금 없이 성공, 오답 네 번 후 건너뛰기, 예고장에서 바로 잠입을 모두 확인했습니다. | 통과 |
| 재방문 | 케이스에서 두 자리 입력 후 보물방 입구와 정문에서 누락된 자료를 읽었습니다. 세 번째 자리로 복귀한 뒤 입력값, 빗금, 오답 메시지와 남은 기회를 확인했습니다. | 통과 |
| 재도전 | 정문, 케이스와 천창에서 실패 후 재시도했습니다. 기회 3회, 자료·매뉴얼 이력과 소거 표시 유지, 루비 상태를 검사했습니다. | 통과 |
| 새 게임 | 엔딩에서 초기화한 뒤 매뉴얼을 먼저 읽고 빈 조사 수첩으로 재방문 없이 다시 탈출했습니다. | 통과 |
| 배포본 | 개발·배포 빌드에서 버전 1.0.1을 확인했습니다. 테스트 코드를 제외한 배포본 ZIP의 169개 파일을 원본과 SHA-256 해시로 대조했습니다. | 통과 |

### 기획서 06의 플레이 체크리스트

v0.14에서 확인한 기획서 39개 항목의 동작을 유지합니다. v1.0.0에서는 기존 모델 검사와 자동 플레이를 다시 실행하고 예고장의 버전 표시도 확인했습니다.

| 분류 | 검사한 항목 | 결과 |
| --- | --- | --- |
| 잠입 전 해독 훈련 | 첫 쌍만 강조, 빗금 사용 여부와 무관한 성공, 오답 힌트와 계속 도전, 훈련 완료·생략 시 정문 초기 상태 | 4개 통과 |
| 탐색과 수첩 | 초기 자료, 빈 곳과 여백, 당직 창구 2곳, 보안 데스크 4곳, 출처와 중복 방지, 밀랍과 절차판 확대, 케이스의 단서 노출 방지, 배경 입력 차단 | 8개 통과 |
| 재방문과 복귀 | 통과한 곳만 표시, 장부 재조사, 해독 상태 보존, 빈 케이스와 중복 보상 방지, 재시도·새 게임 초기화 | 5개 통과 |
| 화면 전환과 매뉴얼 | 현장 입력 차단, 세 장 선택 후 수동 전환, 첫 해독 시 자동 안내 생략, 재도전 중 훈련 미표시, 두 화면에서 재열람과 입력 차단, 오답 조합과 교체 | 6개 통과 |
| 후반부 단서 대조 | 지침서 없이 도장 확인, 수첩 없이 위조 승인서 판별, 절차판과 카드 행의 순서 및 선택 순서 독립성 | 3개 통과 |
| 수동 해독과 제출 | 첫 자리 표식과 개별 빗금, 자리 이동과 지우기, 제출 조건, 기록만 틀린 경우와 숫자만 틀린 경우 | 5개 통과 |
| 마지막 기회와 재도전 | 보물방 마지막 기회 성공, 케이스와 천창 재도전의 루비 소지 차이, 실패 화면 잠금 | 4개 통과 |
| 탈출과 화면 | 첫 자리 0과 자동 엔딩, 연속 제출 차단, 처음부터, 두 해상도의 한글과 버튼 | 4개 통과 |

자동 진행은 uGUI 클릭 판정과 가상 키보드를 사용했습니다. 배치 에디터는 640×480에서 실행했습니다. Windows 개발 빌드는 1280×720, 1920×1080에서 각각 화면 57장을 캡처했습니다. 예고장의 버전 표시와 두 버튼의 위치를 확인했습니다. 사람을 대상으로 한 난이도 평가는 진행하지 않았습니다.

Windows 개발 빌드 로그에 Direct3D 12 정보 큐 조회 진단 메시지가 남았습니다. 두 해상도에서 화면 캡처와 자동 플레이가 완료됐습니다. v1.0.0의 자동 플레이는 에디터와 개발 빌드에서 진행했습니다. 배포용 실행 파일은 빌드 결과, 버전 정보와 ZIP 무결성을 확인했습니다.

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
    $out = Join-Path $PWD.Path "Logs\v101win$height"
    New-Item -ItemType Directory -Force -Path $out | Out-Null
    & '.\Builds\v1.0.1\Test\PhantomThief.exe' -screen-width $width -screen-height $height -screen-fullscreen 0 -museumTest -museumOutput $out -logFile "$out\run.log" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Playthrough failed at $height" }
}
```

`MUSEUM_PLAYTEST`는 개발용 플레이어에만 지정합니다. 로컬 검증 로그는 `Logs/v101win720Build.log`, `Logs/v101release.log`, `Logs/v101win720/run.log`, `Logs/v101win1080/run.log`에 있습니다.
