# BAGGAGE

Meta Quest 3용 수하물 작업 VR 아케이드. Unity 6000.6.0f1과 Android Build Support, Android SDK & NDK Tools, OpenJDK를 사용한다.

## Quest 3에서 플레이

USB 디버깅을 켠 Quest 3에 `Builds/Quest/BAGGAGE-Terminal.apk`를 설치한다. 직전 테스트 APK와 같은 앱 ID를 사용하므로 `adb install -r Builds/Quest/BAGGAGE-Terminal.apk`로 업데이트할 수 있다.

- 양팔을 벌리고 양쪽 **그립**을 누르면 빔 사거리를 보정하고 시작한다. 기본 사거리로 시작하려면 **오른쪽 A**를 누른다. 가벼운 짐은 **트리거** 하나, 무거운 짐은 빔 두 개로 들고 안정된 뒤 두 트리거를 함께 놓는다.
- **왼쪽 스틱**을 써서 노란 바닥 표시 사이를 이동한다. 스틱을 누르면 이동 중 비네팅 강도가 바뀐다.
- 항공기가 작업장에 도착해 화물문을 열면 적재가 시작된다. 전광판에서 남은 실제 시간과 처리량을 확인한다. 짐을 벨트의 입체 표시에 넣고 `지금 놓으면 적재`가 뜨면 놓는다. 도어 클로즈 뒤 30초 동안은 새 짐이 떨어지지 않고, 벨트 적재는 계속할 수 있다.
- 가벼운 짐은 벨트 쪽으로 팔을 앞으로 또는 살짝 위로 휘두르며 트리거를 놓아 던진다.
- 첫 편이 출발하면 게시판에 정산이 나온다. 대기 중 남은 짐을 슈트 옆 팔레트에 모으거나 그대로 두면 다음 편으로 이월된다.
- 두 번째 편부터 가방 한 면의 라이터 스티커를 확인해 벨트 옆 격리함에 놓을 수 있다. 라이터가 벨트에 들어가면 경보와 함께 역주행하고 벨트가 8초간 멈춘다.
- 세 번째 편은 작업 시간이 170초이고 벨트까지의 거리가 3.5m다. 처리율이 50% 미만인 편이 연속 두 번 나오면 그 편에서 끝난다. R3 정산을 마치면 게시판에서 종료 사유와 누적 급여를 볼 수 있다.
- 작업 중에는 **오른쪽 B**를 0.75초 누르면 다시 시작한다. 근무 종료 화면에서는 한 번 누르면 된다.

## Quest 3 성능 측정

보정 화면에서 양쪽 스틱을 **1.5초 눌러** Performance Lab을 연다. 헤드셋을 착용한 상태에서 짐 더미 쪽을 보면 약 90초 동안 100·200·300·400개의 깨어 있는 더미, 슬립 더미, 충돌로 기상하는 더미를 차례대로 측정한다. 오른쪽 B로 R1에 돌아온다.

결과는 `baggage-benchmark.csv`와 Unity 로그의 `[BAGGAGE PERF]` 줄에 기록된다. Quest가 연결된 상태에서는 아래 명령으로 로그를 읽을 수 있다.

```sh
adb logcat -d -s Unity | rg '\[BAGGAGE PERF\]'
```

결과의 `NA`는 해당 플랫폼에서 읽을 수 없는 카운터다. Quest에서는 디스플레이 주사율과 프레임 시간, CPU·GPU 비용, 최대 드로우콜·삼각형 수를 함께 확인한다.

## 빌드 및 검증

Unity에서 **BAGGAGE → Open Terminal**로 게임 씬을 연다. Android가 활성화되어 있으면 **BAGGAGE → Build Quest Terminal APK**를 사용할 수 있다. 이전 Beam Lab, Workshop, Shift, Core는 별도 메뉴에서 열 수 있다.

프로젝트를 여는 Unity 인스턴스를 닫거나 별도 체크아웃에서 다음을 실행한다.

```sh
./Tools/unity-baggage.sh validate
./Tools/unity-baggage.sh generate
./Tools/unity-baggage.sh preview
./Tools/unity-baggage.sh test
./Tools/unity-baggage.sh apk
```

Unity 실행 파일과 APK 출력 경로는 `BAGGAGE_UNITY`, `BAGGAGE_APK_PATH`로 지정할 수 있다. 수치는 `BeamTuning`, 편별 `ShiftSchedule`, Terminal 씬의 컴포넌트 Inspector에서 조정한다. 에디터 부하 테스트 CSV는 `Logs/Baggage/performance-editor.csv`에 저장된다. 수하물 프리팹은 `Assets/Baggage/BeamLab/TerminalBaggage`에서 개별 교체할 수 있다. `preview`는 Unity의 그래픽 렌더링을 사용해 `Logs/Baggage/terminal-*.png`를 만든다.

[진행 기록](Docs/PROGRESS.md) · [검증 목록](Docs/TEST_PLAN.md)
