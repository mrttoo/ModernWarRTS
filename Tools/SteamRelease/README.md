# Bunkoon 2.0.0 · Windows Steam 배포

기존 [Bunkoon 상점](https://store.steampowered.com/app/5672880/)의 무료 본편 업데이트입니다. 기존 Windows 업로드 스크립트와 실행 코드를 기준으로 본편 5672880, Windows 디포 5672881, 루트 실행 파일 Bunkoon.exe를 사용합니다. 이전 문서의 5172350은 이 빌드에 사용하지 않습니다. Steamworks 파트너 콘솔 설정과 실제 구매 계정은 별도 확인 대상입니다.

## 빌드와 사전 검사

저장소 루트에서 PowerShell로 실행합니다. 기존 산출물을 보관하려면 먼저 Builds/SteamRelease 폴더를 다른 위치로 옮겨 두세요. 새 빌드는 비어 있는 디포 폴더를 요구합니다.

```powershell
./Tools/SteamRelease/Prepare-Windows.ps1 -Build -Zip
```

- Unity 6000.3.20f1 경로가 다르면 -Unity로 지정합니다. 에디터에서 Coast > Build Bunkoon Steam Windows를 실행한 후에는 -Build를 생략합니다.
- 일반 CoastBuild.Windows는 Steam 기능을 활성화하지 않습니다. 배포에는 SteamBuild.Windows만 사용합니다. 전용 빌드의 회사명과 제품명은 모두 Bunkoon입니다. 에디터 설정은 빌드 후 복원됩니다.
- Program/ModernWarRTS/Steamworks/steam_api64.dll은 로컬 Steamworks 재배포 파일의 Valve 서명과 내보낸 함수들을 확인한 x64 사본입니다. SDK를 교체할 때는 SteamPlatform의 인터페이스 버전과 빌드 및 검사 도구의 해시도 검토합니다.
- Program/ModernWarRTS/Builds/SteamRelease/5672881만 업로드합니다. ZIP은 수동 전송용으로 실행 파일이 압축 루트에 있습니다. manifest.sha256과 VDF, 검증 로그, 화면 캡처, 디버그 정보는 디포에 넣지 않습니다.
- QA용 SteamBuild.QA는 실제 계정과 분리한 테스트용입니다. Builds/SteamQA/Bunkoon.exe에 -batchmode -coastTest -steamTest -force-d3d11을 전달하면 테스트 자료가 Verification 아래 생성됩니다. 출시용은 해당 인수로 테스트를 시작할 수 없습니다.
- 스킨 4종과 스토리 캠페인은 QA 명령에 `-dlcTest -screen-width 1920 -screen-height 1080`을 추가해 검사합니다. `Verification/units.png`와 `bases.png`는 전장의 3D 모델을 별도 카메라로 촬영한 비교 화면입니다. `story-free.png`와 `story-owned.png`는 4번 임무까지 완료한 계정의 보유 상태별 화면입니다. 로그에서 `DLC_SINGLE_PRODUCT_PASS`, `DLC_SKINS_PASS`, `DLC_STORY_PASS`를 확인하세요. 보유 상태와 승리 직전 상태를 테스트에서 설정하며, 실제 Steam 구매자 권한 조회와 결제는 이 검사에 포함되지 않습니다.
- 같은 QA 명령에 `-languageTest`를 추가하면 언어 선택부터 훈련, 온라인, 계정, DLC, 캠페인 전투, 튜토리얼과 도움말까지 12개 언어를 차례로 검사합니다. 로그의 `BUNKOON_LANGUAGE_PASS`와 Verification의 `languages.png`, `lang-*.png`를 확인합니다.
- 제목 화면의 언어 버튼으로 12개 언어를 즉시 전환합니다. 수동 선택은 이 PC의 계정별 설정에 저장됩니다. 자동 선택은 Steam 게임 언어를 따르고, Steam 연결이 없으면 시스템 언어를 사용합니다. 지원하지 않는 언어는 영어로 표시합니다.
- Unity의 `Assets/Coast/Resources/Steam`에서 Controls.txt와 QueueControls.txt에는 한국어 원문과 번역 11개를, Catalog.txt에는 키와 12개 번역을 탭으로 구분해 기록합니다. 언어 순서는 Catalog.txt의 헤더를 따릅니다. 기존 서버에서 받는 가변 문구는 Receipts.txt에도 원문을 등록합니다. `Test-Locales.ps1`은 배포 준비 시 빈 값과 파일 내 중복 키, 자리표시자, 서버 문구를 검사합니다.

## SteamPipe

기존 빌드 ID와 브랜치를 기록하고 구버전을 이용할 수 있는 별도 브랜치를 보존하는 것을 권장합니다. [SteamPipe 안내](https://partner.steamgames.com/doc/sdk/uploading)에 따라 Steamworks ContentBuilder를 설치한 환경에서 실행합니다. 계정 정보와 인증 코드는 프로젝트에 저장하지 않습니다.

```powershell
./Tools/SteamRelease/SteamPipe.ps1 -SteamCmd $SteamCmdPath -Account $BuildAccount
```

기본 동작은 Preview 1입니다. 파일 목록과 로그를 확인한 후, 업로드가 승인된 경우에만 같은 명령에 -Upload를 지정합니다. 두 VDF 모두 SetLive를 지정하지 않습니다. 업로드 후에는 [Steamworks 빌드 관리](https://partner.steamgames.com/apps/builds/5672880)에서 새 Build ID 및 디포 매니페스트를 확인하고 비공개 테스트 브랜치에 먼저 연결합니다.

## 구매 콘텐츠

모든 리소스는 본편 디포에 포함됩니다. [Steam DLC 가이드](https://partner.steamgames.com/doc/store/application/dlc)에 따라 올바른 App ID와 활성 Steam 사용자에서 [BIsDlcInstalled](https://partner.steamgames.com/doc/api/ISteamApps#BIsDlcInstalled)를 확인합니다. 미보유 콘텐츠는 해당 상점으로 연결됩니다. Steam 연결 실패 시 무료 플레이가 가능하고 구매 콘텐츠는 잠깁니다. 외형은 해당 플레이어 화면에 적용되며 온라인 전투 규칙과 수치는 바뀌지 않습니다.

| DLC | 리뉴얼 버전 동작 |
| --- | --- |
| [지휘관 서포터 팩](https://store.steampowered.com/app/5672910/) | 진홍·금장 부대, 장비와 군기 |
| [설원 전선](https://store.steampowered.com/app/5672920/) | 설원색 부대와 푸른 군기. 지휘관 외형과 교체 |
| [세계대전 스토리](https://store.steampowered.com/app/5672930/) | 25개 장, 총 300개 임무. 1~4는 무료이며 5~300은 기존 스토리 DLC로 이용합니다. 임무는 이전 임무를 승리하면 열립니다. |
| [철의 요새](https://store.steampowered.com/app/5675510/) | 본진에 구리 지붕과 청록 조명. 캠페인은 시작 사령부, 서바이벌과 훈련은 시작 항구 |
| [선봉 지휘본부](https://store.steampowered.com/app/5675520/) | 소유 기지에 금장과 파란색 외형. 동시 적용 시 본진에는 철의 요새 우선 |

전장 기지는 4티어를 유지합니다. 기지 스킨의 기존 1~5단계 원화는 기지 명판과 상세창에 표시됩니다. T1~T3는 각각 1~3단계, 손상된 T4는 4단계, 완전 복구된 T4는 5단계입니다. 전장 3D 모델은 티어별 4종입니다.

## 저장과 계정

- 처음 12개 임무의 순서와 저장 번호를 유지합니다. 13~300은 수도 탈환 이후의 이야기입니다. Steam 사용자를 확인할 수 없는 경우 무료 임무에는 별도 로컬 프로필 `steam-v2/0`을 사용합니다. Steam 연결 후에는 해당 Steam 계정의 진도를 사용합니다.
- 영어 브리핑은 Higgsfield ElevenLabs Eleven v4의 Arthur 프리셋으로 제작했습니다. 원고와 길이는 [EnglishStory.csv](../../Document/EnglishStory.csv)에 있습니다. 게임은 내장 음성을 재생하며 외부 음성 서비스에 접속하지 않습니다.
- Steam QA 로그에서 `BUNKOON_FREE_FOUR_PASS`, `BUNKOON_300_CHECKPOINTS_OK`, `BUNKOON_STORY_GOALS_PASS`, `BUNKOON_STORY_END_PASS`를 확인합니다. 전투 완주를 대신해 테스트에서 일부 승리 상태를 직접 구성합니다.

- Windows 저장 루트는 %USERPROFILE%/AppData/LocalLow/Bunkoon/Bunkoon 입니다. steam-v1/<SteamID64>/content.json 또는 백업에서 스토리 완료 진도, 진행 중 임무 번호와 스킨 선택을 읽습니다. 원본을 변경하지 않습니다.
- 새 자료는 steam-v2/<SteamID64>/content.json 및 mission-NN.bin에 기록합니다. 전투 시간 15초마다, 일시 정지와 이탈 시 저장합니다. 직전 .bak 파일로 복구를 시도합니다. 새 저장본이 없으면 구버전에서 진행하던 임무를 브리핑부터 시작합니다.
- 구버전의 진행 중 전투, 카드, 건설 시설, 장군 성장과 보상은 새 전투 규칙으로 이식하지 않았습니다. 무료 캠페인과 훈련 설정은 기기별 PlayerPrefs에 Steam 계정별 키로 저장합니다. 로그인 토큰은 다른 계정으로 복사하지 않습니다.
- 인터넷 대전은 리뉴얼 게임의 별도 로그인과 서버를 유지합니다. Steam 라이선스가 기존 멀티플레이 계정과 자동 연결되지는 않습니다. 다른 PC의 ELO·친구 목록에는 같은 게임 계정으로 로그인해야 합니다. Steam Cloud 설정 변경은 수행하지 않았습니다.

## 공개 전 확인

1. 파트너 콘솔의 Windows x64 시작 옵션, 기존 설치 경로와 디포, 본편과 DLC 5종의 연결 및 패키지 권한을 확인합니다. 구버전 설치 위 업데이트와 새 설치를 모두 검사합니다.
2. 실제 미구매 계정, 개별 구매 계정, 전체 구매 계정으로 Steam 오버레이와 구매 후 새로고침, DLC 비활성화 후 잠금과 복구, 계정 변경 후 저장 분리를 확인합니다. 로컬 QA의 모의 권한만으로 실제 결제나 라이선스 확인을 대체할 수 없습니다.
3. 기존 Steam Cloud 규칙이 있다면 구버전 파일을 보존하고 새 경로의 계정별 동기화 범위를 점검합니다. Steam Cloud 사용을 공지하기 전에 두 PC에서 충돌과 복구를 시험합니다.
4. 상점에 남은 2D 화면, 카드 수집·시설 건설·지휘관 레벨 해금, 대규모 멀티플레이 태그와 앞서 해보기 설명을 개정합니다. 기지 스킨 5단계의 표시 방식과 유료 스토리 전투 재시작 정책도 고지합니다. 외부 계정이 필요한 기능과 개인정보 안내를 점검합니다.
5. 캠페인과 DLC의 본문, 전투 명령, 훈련과 온라인 화면 등 인터페이스에 12개 언어를 적용했습니다. 일부 문구에는 기계 번역을 사용했습니다. 공개 전 각 언어의 군사 용어와 문맥, 대상 PC의 글꼴을 검수합니다. 음성 지원 범위는 실제 녹음과 별도로 대조해 상점 표기에 반영합니다.
6. 비공개 브랜치에서 설치·업데이트·롤백과 온라인 플레이를 확인한 후 공개를 결정합니다. 롤백 시 기존 Build ID를 선택하고 steam-v1 폴더를 보존합니다.
