# BAGGAGE

Meta Quest 3용 수하물 작업 VR 아케이드 프로토타입. Unity 6000.6.0f1과 Android Build Support, Android SDK & NDK Tools, OpenJDK를 사용한다.

## Quest 3에서 작업장 테스트

개발자 모드와 USB 디버깅이 켜진 Quest 3에 `Builds/Quest/BAGGAGE-Workshop.apk`를 설치한다. 이전 빔 랩과 같은 앱 ID를 사용하므로 `adb install -r Builds/Quest/BAGGAGE-Workshop.apk`로 업데이트할 수 있다.

- 파란색 왼손 컨트롤러와 초록색 오른손 컨트롤러가 추적되는 동안 보인다. 팔을 옆으로 벌리고 양쪽 **그립**을 누르면 빔 사거리를 보정한다.
- 짐에 빔을 대고 **트리거**를 누른다. 큰 짐에 한 손 빔만 걸면 당기는 만큼 진동이 강해진다. 다른 손 빔을 같은 짐에 걸면 들어 올릴 수 있다.
- **왼쪽 스틱**으로 바닥 표시를 따라 이동한다. 스틱을 누르면 이동 비네팅이 약·강·끔 순서로 바뀐다. 실제 몸을 돌려 방향을 바꾼다.
- 신호등이 녹색일 때 벨트 입구에 짐을 놓거나 가벼운 짐을 벨트 쪽으로 던진다. 명중하든 빗나가든 벨트 방향 투척 뒤에는 1.2초 동안 적색이 켜진다. **오른쪽 B**로 실습을 재시작한다.

## 로컬에서 빌드 및 테스트

Unity에서 **BAGGAGE → Open Workshop**으로 작업장 씬을 연다. Android를 활성화하면 **BAGGAGE → Build Quest Workshop APK**를 사용할 수 있다. 초기 빔 랩은 **Open Beam Lab** 메뉴에서 연다.

프로젝트를 여는 Unity 인스턴스를 닫거나 별도 체크아웃에서 아래 배치 명령을 실행한다.

```sh
./Tools/unity-baggage.sh validate
./Tools/unity-baggage.sh generate
./Tools/unity-baggage.sh test
./Tools/unity-baggage.sh apk
```

검증 로그는 `Logs/Baggage`에 저장된다. Unity 실행 파일과 APK 출력 경로는 `BAGGAGE_UNITY`, `BAGGAGE_APK_PATH`로 지정할 수 있다. 빔 수치는 `BeamTuning`, 이동·로더 수치는 Workshop 씬의 컴포넌트 Inspector에서 조정한다.

진행 상황과 실기기 검증 목록은 [Docs/PROGRESS.md](Docs/PROGRESS.md), [Docs/TEST_PLAN.md](Docs/TEST_PLAN.md)에 있다.
