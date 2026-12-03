# BAGGAGE

Meta Quest 3용 수하물 작업 VR 아케이드 프로토타입. Unity 6000.6.0f1과 Android Build Support, Android SDK & NDK Tools, OpenJDK를 사용한다.

## Quest 3에서 빔 테스트

APK는 `Builds/Quest/BAGGAGE-BeamLab.apk`에 생성된다. 개발자 모드와 USB 디버깅이 활성화된 Quest 3을 연결해 Meta Quest Developer Hub 또는 `adb install -r Builds/Quest/BAGGAGE-BeamLab.apk`로 설치한다. 헤드셋 앱 라이브러리에서 BAGGAGE를 실행한다.

- 팔을 옆으로 벌린 상태에서 양쪽 **그립**을 눌러 사거리를 보정한다. 보정 전 빔은 약 0.78m다.
- 작은 짐은 빔을 대고 **트리거** 하나를 누른다. 양손에 하나씩 들거나 빠르게 움직이며 놓아 던질 수 있다.
- 큰 짐은 두 빔을 같은 짐에 대고 **트리거** 두 개를 누른다. 손을 모으고 벌리거나 두 손의 축을 기울여 이동·회전을 확인한다. 한 손을 잠깐 놓았을 때 짐을 다시 겨눠 파지할 수 있다.
- 오른쪽의 상자에 짐을 넣는다. **오른쪽 B**를 누르면 세 짐이 초기 위치에서 다시 떨어진다.

## 로컬에서 빌드 및 테스트

Unity에서 **BAGGAGE → Open Beam Lab**으로 테스트 씬을 연다. Android를 활성화하면 **BAGGAGE → Build Quest Beam Lab APK**를 쓸 수 있다. 배치 명령은 프로젝트를 여는 Unity 인스턴스를 닫거나 별도 체크아웃에서 실행한다.

```sh
./Tools/unity-baggage.sh validate
./Tools/unity-baggage.sh generate
./Tools/unity-baggage.sh test
./Tools/unity-baggage.sh apk
```

기본 Unity 경로가 다르면 `BAGGAGE_UNITY`에 실행 파일 경로를, 빌드 경로를 바꾸려면 `BAGGAGE_APK_PATH`에 APK 경로를 설정한다. 로그와 테스트 결과는 `Logs/Baggage`에 저장된다. 룸과 수하물은 `Assets/Baggage/BeamLab`에 있고, Inspector의 `BeamTuning`에서 조작 수치를 수정할 수 있다.

진행 상황과 실기기 검증 목록은 [Docs/PROGRESS.md](Docs/PROGRESS.md), [Docs/TEST_PLAN.md](Docs/TEST_PLAN.md)에 있다.
