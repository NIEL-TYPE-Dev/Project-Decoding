# Project Decoding 개발 및 검증 기록

2026-12-21 · 최초 커밋 전 · 프로젝트 루트는 이 저장소의 최상위 폴더입니다.

## 환경과 구조

- [Unity 6000.7.1f1 LTS](https://unity.com/releases/editor/whats-new/6000.7.1f1) · 리비전 `d6f3d73be958` · 2D 모드 · Built-in Render Pipeline · Windows x64 Mono. `ProjectSettings/ProjectVersion.txt`, `EditorSettings.asset`, `GraphicsSettings.asset`에서 확인할 수 있습니다.
- `Packages/manifest.json`과 `packages-lock.json` 기준 uGUI 2.7.0, Input System 6.7.0 및 엔진 내장 모듈을 사용합니다. `ProjectSettings.asset`에서 새 입력 시스템과 창 크기 변경을 활성화했습니다. Unity MCP는 연결하지 않았습니다.
- `EditorBuildSettings.asset`의 유일한 씬은 `Assets/PhantomThief/Scenes/Museum.unity`입니다. 직교 카메라와 Museum 오브젝트가 있으며, MuseumGame의 stageData에 [Stages.json](../../Assets/PhantomThief/Data/Stages.json)이 연결돼 있습니다. 이 파일이 기획서의 고정 데이터 원본입니다.
- `Assets/PhantomThief/Scripts`는 Assembly-CSharp, `Editor`는 Assembly-CSharp-Editor에 속합니다. 네임스페이스는 PhantomThief입니다. 별도 네트워크나 세이브 시스템은 없습니다.
- `Model/StageBook.cs`가 입력 데이터를 검사하고 `Model/GameSession.cs`가 선택, 복원, 제출, 루비와 단계 전환을 담당합니다. `MuseumGame.cs`는 키보드와 버튼을 연결하고 마지막 잠금이 열리면 2.4초 후 엔딩을 한 번 표시합니다.
- `UI`의 StoryView와 PuzzleView는 1280×720 기준 Canvas에 표시됩니다. `Art/DeviceArt.cs`가 도입, 장치 다섯 개의 잠금 전후, 엔딩을 그립니다. `Chimes.cs`가 효과음을 생성합니다. 최종 일러스트, 배경음악, 영구 저장은 포함하지 않았습니다.

## 검증 결과

| 항목 | 관찰한 결과 | 판정 |
| --- | --- | --- |
| 고정 데이터 | 5단계 × 8개 조합 전체가 기대값과 일치하고 단계마다 끝자리 단서에 일치하는 조합이 하나임 | 통과 |
| 에디터 컴파일, 씬, Windows 빌드 | 등록된 첫 씬과 데이터 참조를 검사함. 개발 및 일반 빌드 모두 오류 0건, 경고 0건 | 통과 |
| 기획서 1~4 | 첫 조합의 앞자리 0, 교체, 해제, 복원, 입력값 독립, 같은 끝자리 오답 한 번에 기회 한 번 차감 | 통과 |
| 기획서 5~8 | 2단계 마지막 기회 성공, 4단계 재시도 시 루비 미보유, 5단계 재시도 시 보유, 실패 중 입력 차단 | 통과 |
| 기획서 9~11 | 세 자리 제출 금지, Backspace와 첫 자리 0, 천창 중복 제출 방지, 자동 엔딩, 새 게임 후 초기화 | 통과 |
| 기획서 12 | 1280×720, 1920×1080에서 카드 6장과 제출 버튼의 클릭 영역을 검사하고 한글, 긴 제목 및 입력 영역을 캡처로 확인함 | 통과 |

두 해상도에서 Windows 개발 빌드를 각각 처음부터 새 게임까지 자동 실행했습니다. uGUI의 클릭 판정과 가상 키보드를 사용했고, 숨긴 창의 화면은 같은 Canvas를 RenderTexture에 그려 해상도별 16장씩 저장했습니다. 일반 빌드에서는 게임을 직접 실행해 도입 화면을 확인했습니다. 에디터 Play 모드에서 같은 전 구간을 손으로 재현하는 검사는 별도로 진행하지 않았습니다.

초기 실행 시 만료된 세션으로 종료 코드 198이 발생했습니다. 사용자가 로그인한 후 Unity Personal 활성화와 빌드를 확인했습니다. 숨김 창의 빈 캡처와 포커스 없는 키보드 입력 문제는 테스트에서 각각 별도 렌더링과 가상 장치로 수정해 다시 검증했습니다. Direct3D 12 진단 큐 조회 메시지가 있었으며 두 해상도 모두 렌더링 및 플레이에 성공했습니다.

## 다시 검사하기

에디터의 **Phantom Thief → Run Model Tests** 메뉴로 데이터와 진행 규칙을 검사할 수 있습니다. 전체 빌드 및 재현은 에디터에서 이 프로젝트를 닫은 뒤 루트에서 PowerShell로 실행합니다.

```powershell
$editor = Join-Path $env:LOCALAPPDATA 'Unity\Hub\Editor\6000.7.1f1\Editor\Unity.exe'
New-Item -ItemType Directory -Force Logs | Out-Null
foreach ($mode in 'Development','Windows') {
    & $editor -batchmode -nographics -quit -projectPath $PWD.Path -buildTarget Win64 -executeMethod "PhantomThief.MuseumBuild.$mode" -logFile "$PWD\Logs\$mode.log" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "$mode build failed" }
}
foreach ($height in 720,1080) {
    $width = [int]($height * 16 / 9)
    $out = Join-Path $PWD.Path "Logs\final$height"
    New-Item -ItemType Directory -Force $out | Out-Null
    & '.\Builds\Test\PhantomThief.exe' -screen-width $width -screen-height $height -screen-fullscreen 0 -museumTest -museumOutput $out -logFile "$out\run.log" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Playthrough failed at $height" }
}
```

빌드 진입점은 `Editor/MuseumBuild.cs`, 플레이 검사는 `Scripts/Testing/Playthrough.cs`입니다. 개발 빌드에만 `MUSEUM_PLAYTEST`를 추가합니다. 이 PC에서 마지막으로 확인한 로그는 `Logs/final720Build.log`, `Logs/Windows.log`, `Logs/final720/run.log`, `Logs/final1080/run.log`입니다.
