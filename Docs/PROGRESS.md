# 진행 상황

## Phase 0

- Unity 6000.6.0f1과 Android Build Support, SDK, NDK, OpenJDK 설치를 확인했다. URP 17.6.0, Input System 1.20.0, XR Core Utils 2.6.0, XRI 3.6.0, XR Management 4.7.0, OpenXR 1.18.0, Meta OpenXR 2.6.1, Test Framework 1.8.0이 해결된 상태다.
- 프로젝트에 연결된 Unity MCP로 실행 환경을 확인했다. 이후 Unity 배치로 Android 환경 검증을 실행해 종료 코드 0을 확인했다. 시스템 Git이 Xcode 라이선스에 막혀 GitHub Desktop에 포함된 Git을 사용했다.
- 로컬 환경 체크포인트 `5e1e8d9`. GDD 원본의 SHA-256은 작업 전후 `53957ff31f59a6c0b5e6bb11766ab3591a2c98674b9e5067f93fe8099c8609a5`이다.

## Phase 1

- `BeamLab.unity`와 임시 가방 프리팹 2개를 생성했다. 한 손·양손 빔, 프레임률 독립 추종, 점유, 해제·유예, 재파지, 무거운 짐의 던지기 차단과 가벼운 짐의 물리 초기 속도를 구현했다. 랩에서 세 가방을 낙하시켜 투입 상자에 옮겨볼 수 있다.
- 생성 재실행 후 생성 폴더 파일 22개의 SHA-256이 동일했다. Unity Test Framework에서 EditMode 13개, PlayMode 6개가 통과했다.
- 오른손 B로 세 가방의 배치와 상호작용 상태를 초기화한다. 코어 로더 기능과 R1~R3는 Phase 2부터 구현한다.
- Unity Android 빌드에 성공했다. 개발용 APK는 `Builds/Quest/BAGGAGE-BeamLab.apk`에 보관했다. 실제 APK는 62,054,185바이트이며 SHA-256은 `c59e067b414df8e938893890e4fb7c26e048c8984d3e1c69b843c991237dd747`이다.
- APK v2 서명, Android ARM64, OpenXR 로더 포함 및 Quest 3 매니페스트 대상을 확인했다. ADB에 연결된 기기가 없어 기기 설치·실행, Touch Plus 추적·진동, 조작감, 72fps는 실기기 검증을 기다린다.

## Phase 2

- 사용자가 기존 APK에서 Quest 조준과 진동이 출력됨을 확인했다. Workshop에는 추적 상태와 연동한 좌우 컨트롤러 모델과, 무거운 짐의 한 손 빔 접점·당김 강도 피드백을 추가했다.
- 3m 지정 경로의 스무스 이동, 비네팅 3단계, 공간 신호등이 달린 벨트로더, 릴리스 기준 1.2초 쿨다운과 물리 궤적 적재를 구현했다. 오른쪽 B로 원위치, 수하물, 로더 상태를 초기화한다.
- 작업장 생성 반복 시 씬 체크섬이 같았다. Unity EditMode 14개와 PlayMode 13개가 통과했다.
- Android ARM64 Workshop APK 빌드에 성공했다. `Builds/Quest/BAGGAGE-Workshop.apk`의 SHA-256은 `e1c9c7238346e910f0d5cddd601e1ac327058307b5fb74cac47aea16dc3c96ab`이다. Quest 3 대상, OpenXR 로더와 기존 APK와 동일한 인증서를 확인했다.
- 새 APK의 착용 검증은 남았다. 컨트롤러 표시, 한 손 빔 진동 곡선, 지정 경로 왕복, 멀미 완화 및 적재 조작을 확인한 뒤 Phase 3의 R1 진행으로 이어간다.

## Phase 3·4

- Shift 씬에서 팔 길이 보정, R1 튜토리얼, 전광판, 실제 출발 기준 60초 최종 호출과 30초 도어 클로즈, 정산 게시판과 대기를 연결했다.
- R1 37개, R2 53개의 고정 낙하를 배치했다. R1에는 위험물이 없고 R2에는 라이터 표시 짐 11개가 있다.
- 8초 로더 정지 및 역주행, 적발 시 잠정 실적 취소, 격리, 정리 구역 24개와 재획득, 더미 높이 기반 이동 저하, 급여에만 반영되는 이월을 구현했다.
- Unity EditMode 22개와 PlayMode 19개가 통과했다. 생성기를 재실행해 Shift 씬과 두 편의 시퀀스 에셋이 동일함을 확인했다.
- Android ARM64 Shift APK를 빌드하고 Quest 3 대상, OpenXR 로더, 기존 Workshop APK와 같은 서명을 확인했다. `Builds/Quest/BAGGAGE-Shift.apk`의 SHA-256은 `22990b67ab65f83d5bd478abda46be6235f190f48bc0416e45de6faf8602a3c8`이다.
- ADB에 연결된 기기가 없어 이번 APK의 착용 검증과 72fps 측정은 남았다. Phase 5는 R3, 연속 미달과 완주 처리, 임시 가방 확장을 이어간다.

## Phase 5

- Core 씬에서 R1~R3 고정 시퀀스, 3.5m의 R3 작업 동선과 고정 낙하 53개를 연결했다. 가벼운 짐 6종과 무거운 짐 6종의 임시 프리팹을 풀링에 연결했다.
- 50% 미만 2연속 종료와 R3 완주, 남은 짐 보존, 누적 급여 게시판과 전면 재시작을 연결했다.
- EditMode 27개와 PlayMode 21개가 통과했다. 씬·R3 시퀀스·수하물 프리팹과 메시 파일 50개의 체크섬은 재생성 후 같았다.
- Android ARM64 Core APK의 Quest 3 대상, OpenXR 로더 및 직전 Shift APK와의 서명 일치를 확인했다. `Builds/Quest/BAGGAGE-Core.apk`의 SHA-256은 `b485e3f61e97b54e1a462f92d2fe0fcab1464d328acd17dd4df0f5f65ef86754`이다.
- ADB에 연결된 Quest가 없어 착용 검증과 72fps·누적 더미 부하 측정은 Phase 6에 남았다.

## Phase 6

- 가방 12종과 라이터 스티커의 서브메시를 각각 1개로 줄이고 공용 URP 머티리얼을 적용했다. 더미 등록은 바닥의 느슨한 짐만 대상으로 하며 안착 경계를 캐시한다.
- 100·200·300·400개 × 활성·슬립·충돌 기상 케이스를 포함한 성능 측정 씬을 만들었다. 결과는 CSV와 Unity 로그에 남는다.
- EditMode 27개와 PlayMode 22개가 통과했다. 생성 파일 52개의 체크섬이 재실행 전후 일치했다. 에디터에서 12개 부하 케이스의 물리·기상 동작과 CSV 출력을 검증했다.
- `Logs/Baggage/Quest/performance-editor.csv`는 무그래픽 에디터 기록이다. Quest CPU/GPU·드로우콜·실제 주사율에 대한 결과는 기기에서 수집한다.
- Android Vulkan 가방 셰이더와 ARM64 APK 빌드가 성공했다. 코어 게임·부하 씬 포함, Quest 3 매니페스트, OpenXR 라이브러리 및 기존 Core APK와 동일한 서명을 확인했다. `Builds/Quest/BAGGAGE-Quest.apk`의 SHA-256은 `81a65519ef4a00212134d071e418b8bce921106f4ab3f8fc71b4700078165866`이다.
- ADB에 연결된 Quest가 없어 착용 검증 및 72fps·드로우콜·GPU 측정은 남았다. 실측 결과가 확보되면 런타임 더미 병합 필요성을 판단한다.

## Terminal 폴리싱

- Terminal 작업장을 새 기본 진입점으로 구성했다. 작업장 구조, 슈트, 벨트, 항공기 화물칸, 격리·보관 지점, 좌우 추적 모델과 가방 12종을 교체했다.
- 조준점, 밀기 강도에 따른 이동, 명시적 근무 시작, 재시작 길게 누르기, 남은 실제 시간, 로더 상태와 투입 결과의 공간 피드백을 구현했다. 투입구 허용 범위를 넓히고 라운드별 적중 기록을 추가했다. 편별 일정과 보상은 GDD v1.5를 따른다.
- EditMode 27개와 PlayMode 25개가 통과했다. Terminal 생성 파일 120개의 체크섬이 생성기를 다시 실행한 뒤에도 같았다. 조준 차폐·사거리, 스틱 정밀 이동, 시작 대기, 수하물 12종 단일 메시·머티리얼, 작업 종료 경계의 실제 판정을 검증했다.

## Quest 착용 테스트 후 수정

- 과하게 좁게 느껴졌던 투입구와 벨트를 함께 확장했다. 가방 표면이 실제 범위에 닿는지 판정하고 입체 윤곽과 즉시 놓기 피드백을 연결했다.
- 수하물 12종과 정리·격리 구역의 크기를 조정했다. 가벼운 짐 투척의 손 속도 전달을 개선하고 제한 각도 안에서 벨트 방향의 포물선 조준을 보조한다.
- 진행과 정산을 한국어로 바꾸고 항공기의 도착, 도크 진입, 화물문 개방과 출발을 연결했다.
- 최종 소스는 Unity EditMode 27개와 PlayMode 27개를 통과했다. 생성된 Terminal 씬의 한글 글리프, 범위 외곽선과 콜라이더 일치, 큰 짐의 슈트 통과 여유, 모서리가 겹치는 무거운 짐 적재와 3m 물리 투척을 확인했다.
- Terminal 씬과 성능 씬, 가방과 한글 글꼴을 포함한 Android ARM64 Quest 3 APK를 빌드했다. APK SHA-256은 `069e3808621286a01e56ac99db2923c65b98f5dbb847286f760a293916887539`이다. 기존 사용 중인 `BAGGAGE.apk`와 서명이 같고 Quest 3 매니페스트 및 OpenXR 로더를 확인했다.
- 최종 생성 에셋과 메타데이터 122개는 재실행 후 체크섬이 일치했다. 최종 렌더와 테스트·빌드 기록은 `Logs/Baggage/Terminal`에 있다.
- ADB에 연결된 Quest가 없어 이 APK의 실기기 설치·실행과 실제 투척 체감 및 프레임 시간 측정이 남았다.
