# Project Decoding v0.9 개발 및 검증 기록

2026-12-21 · [Notion 기획서](https://app.notion.com/p/43da373d62b381c7a553da12b922ac2e) · Windows x64

## Unity에서 실행하기

이 저장소의 루트를 Unity 6000.7.1f1 LTS로 엽니다. Project 창에서 [Assets/PhantomThief/Scenes/Museum.unity](../../Assets/PhantomThief/Scenes/Museum.unity)를 열고 **Play**를 누릅니다. 도입 화면에서 **시작**을 선택하고 Game 창에 포커스를 둔 채 숫자를 입력합니다. Inspector에서 따로 연결할 항목은 없습니다.

- 에디터 리비전은 `d6f3d73be958`입니다. Built-in Render Pipeline의 2D 프로젝트이며 uGUI 2.7.0과 Input System 6.7.0을 사용합니다. Windows 플레이어는 Mono로 빌드합니다.
- 등록된 유일한 씬에 직교 카메라와 Museum 오브젝트가 있습니다. 기존 씬과 데이터 에셋의 GUID를 유지해 `MuseumGame.stageData`가 [Stages-v0.9.json](../../Assets/PhantomThief/Data/Stages-v0.9.json)을 가리킵니다. 에디터의 파일 경로를 런타임에서 읽지 않습니다.
- 이번 작업은 v0.7에서 사용하던 전용 씬을 이어서 사용합니다. 기존 실행 파일과 ZIP은 보존하고 새 빌드는 `Builds/v0.9/`에 분리했습니다. 배포 버전은 `ProjectSettings/ProjectSettings.asset`에서 0.9로 지정했습니다.

## 구현 내역

아래 경로는 `Assets/PhantomThief/` 기준입니다.

| 파일 | 역할 |
| --- | --- |
| `Data/Stages-v0.9.json`, `Scripts/Model/StageBook.cs` | 기획서의 첨부 JSON을 사용합니다. 5개 장소, 30장 기록, 출처 9개와 열람·자동 보관 규칙을 검사합니다. |
| `Scripts/Model/GameSession.cs` | 각 행의 선택, 의심 표시, 계산 메모, 수첩, 네 자리 문자열, 남은 기회와 루비 상태를 관리합니다. 제출할 때 기록 세 장과 입력을 함께 판정합니다. |
| `Scripts/MuseumGame.cs`, `Scripts/UI/StoryView.cs` | 씬 시작 시 Canvas와 입력 이벤트를 구성합니다. 도입과 퍼즐, 결과, 천창이 열린 뒤 2.4초 후 엔딩, 새 게임을 연결합니다. |
| `Scripts/UI/PuzzleView.cs`, `Notebook.cs`, `MuseumUI.cs` | 장소별 조사 버튼, 그림을 누르는 영역, 출처가 있는 수첩과 바로가기, 조작에 따른 화면 전환과 한글 줄바꿈을 담당합니다. |
| `Scripts/UI/RecordCard.cs`, `MarkGrid.cs`, `FieldGuide.cs` | 선택과 의심 표시를 구분합니다. 표식 네 묶음을 세 줄로 표시합니다. 해독법은 고정 예시만 보여 주며 열려 있는 동안 퍼즐 입력을 막습니다. |
| `Scripts/UI/Plate.cs`, `Scripts/Art/DeviceArt.cs` | 도입과 엔딩의 박물관·괴도, 장치 다섯 개의 잠금 전후, 밀랍 봉인, 천창 배선을 기본 도형으로 그립니다. 최종 일러스트는 후속 작업입니다. |
| `Editor/ModelTests.cs`, `Editor/MuseumBuild.cs`, `Scripts/Testing/Playthrough.cs` | 데이터 검산, 씬과 에셋 연결, Play 모드 자동 진행 및 Windows 빌드와 화면 검사를 담당합니다. |

영구 저장과 별도 인벤토리는 기획 범위에서 제외됐습니다. 한글은 운영체제 글꼴을 사용합니다. 프로젝트에 외부 원화나 폰트 파일을 추가하지 않았습니다.

## 검증 결과

| 검사 | 확인한 동작 | 결과 |
| --- | --- | --- |
| 데이터 | 단계별 8개씩 총 40조합이 모두 네 자리로 해석되며, 세 조건을 모두 만족하는 조합은 단계당 하나입니다. 조사 여부 8개 경로에서 후속 필수 자료가 보존됩니다. | 통과 |
| Unity 컴파일과 씬 | 빌드 목록 첫 씬, 카메라, MuseumGame과 데이터 참조를 검사했습니다. 개발용과 배포용 Windows 빌드 보고서 모두 오류 0건, 경고 0건입니다. | 통과 |
| 처음부터 엔딩까지 | 에디터 Play 모드와 Windows 개발 빌드에서 도입, 다섯 잠금, 루비 획득, 자동 엔딩을 진행했습니다. | 통과 |
| 재도전 | 4단계 실패 시 루비는 케이스 안에 있고 5단계 실패 시 보유합니다. 해당 단계에서 3회로 복귀하고 선택과 계산 메모가 초기화됩니다. | 통과 |
| 새 게임 | 엔딩에서 도입으로 복귀하고 사전 자료 두 건만 남습니다. 조사 없이 다시 진행해도 케이스에서 이전 단서 두 건을 대조할 수 있습니다. | 통과 |
| 배포 | 일반 빌드에서 테스트 코드가 빠졌고, 실행해 도입을 확인했습니다. ZIP의 169개 파일을 원본 길이와 대조하고 모두 읽었습니다. | 통과 |

### 기획서 06의 플레이 검사 18개

| 항목 | 관찰 결과 | 판정 |
| --- | --- | --- |
| 단서와 수첩 6개 | 정문 2곳과 보안 데스크 1곳만 조사 가능하고, 중복 열람과 조사 생략을 처리합니다. 금고 외부 도장, 별도 문서가 없는 케이스, 천창 구역별 배선, 수첩 유지와 초기화를 확인했습니다. | 6개 통과 |
| 해독과 제출 4개 | 첫 묶음의 점 배열, 카드·자릿수에 따른 버튼 상태, 카드 교체 시 입력 유지와 계산 표시 초기화, 기록만 틀린 경우와 숫자만 틀린 경우의 오답 처리를 확인했습니다. | 4개 통과 |
| 마지막 기회와 재도전 4개 | 보물방 마지막 기회 성공, 케이스와 천창의 각 재도전, 실패 화면의 카드·입력·제출 차단을 확인했습니다. | 4개 통과 |
| 탈출과 화면 4개 | 세 자리 제출 차단, 첫 자리 0, 천창 연속 클릭과 엔딩 1회 전환, 처음부터, 두 해상도에서 한글과 버튼 위치를 확인했습니다. | 4개 통과 |

Play 모드는 배치 에디터에서 640×480으로 실행했습니다. Windows 개발 빌드는 1280×720, 1920×1080에서 각각 UI 클릭 판정과 가상 키보드를 사용했습니다. 숨긴 창에서도 화면을 검사하기 위해 같은 Canvas를 RenderTexture에 그려 각 24장을 저장했습니다. 일반 빌드는 실행과 첫 화면을 확인했고 전체 자동 진행은 에디터와 개발 빌드에서 수행했습니다. 사람을 대상으로 한 난이도 평가는 진행하지 않았습니다.

초기 검사에서 수첩 출처가 화살표에 닿아 중복된 명칭을 줄이고 첫 페이지의 이전 버튼을 수정했습니다. 에디터의 사용자 정의 UI 도형에 CanvasRenderer 의존성을 명시하고, 해독법이 열릴 때 퍼즐의 클릭을 차단했습니다. 에디터 시작 시 검색 인덱스 예외와 새 책갈피가 나타나기 전 클릭을 피하도록 Play 진입과 테스트 입력 시점을 조정했습니다. 수정한 상태에서 전체 검사를 다시 통과했습니다. 이 PC의 Direct3D 12 정보 큐 조회 진단 메시지가 있었으나 렌더링과 입력은 정상 동작했습니다.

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
    $out = Join-Path $PWD.Path "Logs\v09final$height"
    New-Item -ItemType Directory -Force -Path $out | Out-Null
    & '.\Builds\v0.9\Test\PhantomThief.exe' -screen-width $width -screen-height $height -screen-fullscreen 0 -museumTest -museumOutput $out -logFile "$out\run.log" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Playthrough failed at $height" }
}
```

`MUSEUM_PLAYTEST`는 개발용 플레이어에만 지정합니다. 이번 검증의 로컬 로그는 `Logs/v09EditorPlay4.log`, `Logs/v09final720Build.log`, `Logs/v09Windows.log`, `Logs/v09final720/run.log`, `Logs/v09final1080/run.log`에 있습니다. 화면 캡처에는 풀이가 포함돼 있어 예시 이미지 두 장만 문서에 넣었습니다.
