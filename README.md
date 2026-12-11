# 버블을 이용한 점포 비교집단 탐색

왕덕원의 박사학위논문 「몰입형 3차원 환경에서 공간 관계의 시각화를 통한 판단 지원 연구」 제6장 Study 3의 Unity 재현 프로젝트이다. 기준 점포와 비교 점포의 운영지표 차이를 살펴보고, 버블의 반경을 바꿔 어떤 점포가 비교집단에 들어오거나 빠지는지 확인할 수 있다.

## Windows에서 실행

**Unity 설치 없이 실행하려면** [Windows 실행본](https://github.com/DeokwonWang/Study3-PeerLab/releases/download/v1.0.0/Study3-PeerLab-Windows.zip)을 내려받아 전체를 압축 해제한 뒤 `WangganePeerLab.exe`를 실행한다. 소스에서 같은 장면을 열거나 빌드하려면 아래 순서를 따른다.

1. 프로젝트를 압축 해제한다. Unity Hub에서 Unity **6000.3.9f1**과 Windows 빌드 지원 모듈을 설치한다.
2. 프로젝트 루트에서 PowerShell을 열고 `.\tools\Prepare-Font.ps1`을 실행한다. 원 배포처에서 Noto Sans CJK KR Regular를 받아 SHA-256을 검증한다. 같은 글꼴 파일이 이미 있다면 `.\tools\Prepare-Font.ps1 -LocalFile 'D:\Fonts\NotoSansCJKkr-Regular.otf'`처럼 경로를 지정할 수 있다. 최초 실행 시 Unity 패키지와 글꼴을 받는 데 인터넷 연결이 필요하다. 의존성을 갖춘 뒤에는 점포 조회와 비교 모두 로컬에서 실행된다.
3. Unity Hub의 **Add → Add project from disk**에서 `Assets`, `Packages`, `ProjectSettings`가 함께 있는 폴더를 연다. `Assets/PeerLab/PeerLab.unity`를 두 번 누르고 **Play**를 선택한다. 마우스로 점포를 클릭하고, `+`와 `−`로 반경을 조절한다. 드래그하면 좌표계가 회전하고 마우스 휠로 확대할 수 있다.
4. 독립 실행 파일이 필요하면 Windows 빌드 대상으로 전환하고 **Bubble Ruler → Build Windows peer lab**을 선택한다. `Builds/Windows/WangganePeerLab.exe`를 실행한다. 실행 파일과 같은 위치의 데이터 폴더 및 라이브러리를 함께 유지한다.

## Meta Quest에서 실행

Unity Hub에서 같은 편집기에 **Android Build Support**, **Android SDK & NDK Tools**, **OpenJDK**를 설치한다. Unity에서 Android 빌드 대상으로 전환한 뒤 **Peer Lab → Build Quest Android APK**를 선택한다. 생성 파일은 `Builds/Quest/WangganePeerLab.apk`이다. 개발자 모드의 Quest를 USB로 연결해 디버깅을 허용하고, Android SDK의 `adb install -r Builds/Quest/WangganePeerLab.apk`로 설치한다. 헤드셋의 알 수 없는 출처 앱 목록에서 실행한다. OpenXR와 Touch 컨트롤러를 사용하며 트리거로 점포를 지목하고 그립으로 반경을 조절한다. 논문의 시나리오 시연과 화면 캡처는 Windows에서 수행하였다.

## 제6.5절 재현

| 장면 | 조작 | 예시 자료에서 확인할 결과 |
|---|---|---|
| 유사 점포 | 시작 화면에서 왕가네 중심의 버블을 확인한다. | 비교 점포 10곳, 평균 객단가 17,094원 |
| 개별 비교 | 왕가네를 누른 뒤 S17을 선택한다. | 두 점포 모두 하루 주문 46건. 객단가 16,789원과 18,705원, 표준화 거리 1.29 |
| 고이익 교집합 | 왕가네 반경은 1.38로 두고 S09 반경을 2.00에서 2.70으로 바꾼다. | 공통 점포 0곳에서 4곳(S01·S11·S13·S17), 4곳의 평균 객단가 17,828원 |
| 범위 변화 | 기준 반경 1.38을 누른 뒤 1.41로 확장한다. | S10·S21이 추가되어 10곳에서 12곳으로 증가. 평균 객단가 17,094원에서 16,780원으로 변화 |

실행 중 **화면 저장**을 누르면 당시 화면과 비교 조건(JSON)이 저장된다. 수치만 다시 계산하려면 프로젝트 루트에서 Python 3.8 이상으로 `python tools/check_example.py`를 실행한다. 이 검산은 Unity와 별도로 배포용 JSON을 읽어 논문 예시와 대조한다.

## 다른 점포 자료 사용

입력 파일은 `Assets/StreamingAssets/osiria-study-demo.json`이다. 수정한 자료는 Unity에서 장면을 다시 실행하거나 프로그램을 다시 빌드해 적용한다. Windows 빌드에서는 실행을 종료하고 `WangganePeerLab_Data/StreamingAssets`의 같은 파일을 바꾼 뒤 다시 실행할 수도 있다.

- `homeId`에는 기준 점포의 고유 ID, `homeLabel`에는 화면에 쓸 이름을 넣는다. `shops`에는 기준 점포를 포함해 최소 두 곳을 입력한다. 각 점포의 고유 ID는 서로 달라야 한다.
- 각 행에 `id`, `candidate: false`, `values.ticket`(주문 1건당 평균 매출액, 원), `values.orders`(일일 주문 수, 건), `profit`(일일 영업이익, 원)을 정수로 기록한다. 점포 간 집계 기간·영업일·판매 채널을 맞춘다. 프로그램은 비교 점포를 입력 ID 순서로 정렬한 뒤 S01부터 표시한다.
- 점포별 좌표는 각 지표에서 기준 점포의 값을 빼고, 입력한 전체 점포의 해당 지표 표준편차(분모 N)로 나누어 구한다. 세 좌표로 계산한 직선거리와 설정한 반경을 비교한다. 거리의 단위는 표준화된 운영지표이므로 반경 1.38은 지리적 거리 1.38km를 뜻하지 않는다.
- 초기 비교집단은 기준 점포에서 열 번째로 가까운 점포까지의 거리를 사용한다. 비교 점포가 열 곳보다 적으면 가장 먼 점포까지 포함한다. 고이익 기준은 비교 점포 가운데 일일 영업이익이 가장 큰 점포이다. 자료를 바꾸면 이 점포와 편입 결과를 다시 계산한다. 1.38·1.41 등의 바로가기 반경과 검산의 기대값은 논문 예시의 설정이다.

## 자료와 기여자

예시에는 기준 점포 왕가네와 비교 점포 27곳의 분석용 지표를 담았다. 논문은 왕가네의 배달채널 관측값과 지역 매출 통계를 참고하여 시나리오용 영업지표를 구성하였다. 예시의 각 행은 이 시나리오를 재현하는 수치이며, 개별 비교 점포의 장부나 실제 영업실적을 뜻하지 않는다. 익명 코드와 세 분석지표만으로 동일한 점포 간 거리와 집단 통계를 계산할 수 있다.

Study 3의 기획과 선행 구현은 박지섭(2026)의 「버블 룰러 가설 탐색 도구 개발 기획서」와 제공받은 선행 구현을 바탕으로 한다. 이 패키지는 왕덕원의 학위논문에서 사용한 점포 비교 장면, 입력 예시와 검산 절차를 함께 제공한다. 글꼴은 [Noto CJK](https://github.com/notofonts/noto-cjk)의 SIL Open Font License 1.1을 따르며, 저작권 표시와 원문은 `Assets/PeerLab/Resources/PeerLab/NOTICE.txt` 및 `OFL.txt`에 있다. Unity와 OpenXR 패키지는 Unity Package Manager를 통해 설치한다.
