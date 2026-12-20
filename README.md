# SHHH! — 오늘만큼은 참지 않는 출근길

평소엔 참고 넘겼던 출근길 지하철의 소음을, 오늘만큼은 참지 않고 맨손으로 해결하는 1인칭 VR 코미디입니다.
Meta Quest 3 핸드트래킹 전용으로, 컨트롤러 없이 실제 의자에 앉아 플레이합니다.

중앙대학교 예술공학부 캡스톤 디자인 2026-2 · 팀 MANIAC

![SHHH! 대표 장면](docs/cover.png)

## 링크
- 플레이 영상: https://drive.google.com/file/d/1Sybmv5LMUNcUBtxU3au_N69qEtWx7_aP/view?usp=sharing
- APK 다운로드 (Meta Quest 3): 
https://drive.google.com/file/d/1_H1QS_xx5ww0wN97WmFkP12CxMq2n_Gu/view?usp=sharing 

## 게임 구성
서울 지하철 2호선 홍대입구 → 문래, 네 구간에서 소음원 승객을 한 명씩 해결합니다.

| 씬 | 구간 | 소음원 | 플레이어 행동 |
| --- | --- | --- | --- |
| 1 과자 | 홍대입구 → 합정 | 부스러기를 흘리며 과자 먹는 학생 | 부스러기를 쓸어 모아 과자 하나로 만들어 봉지에 넣기 |
| 2 잡상인 | 합정 → 당산 | 카트를 끌며 선전하는 잡상인 | 손을 휘둘러 카트를 밀어 보내기 |
| 3 휴대폰 | 당산 → 영등포구청 | 스피커로 영상을 크게 보는 아저씨 | 휴대폰을 빼앗아 화면을 눌러 끄고 돌려주기 |
| 4 코골이 | 영등포구청 → 문래 | 다리를 벌리고 코 고는 아저씨 | 머리를 받쳐 고개를 세우고 다리 모아 주기 |

해결한 씬은 목격자 시점의 사진으로 남아, 마지막에 가상 SNS 게시물로 올라옵니다.

| | |
| --- | --- |
| ![씬 1 과자](docs/scene1.png) | ![씬 2 잡상인](docs/scene2.png) |
| ![씬 3 휴대폰](docs/scene3.png) | ![씬 4 코골이](docs/scene4.png) |

## 개발 환경
- Unity 6 (6000.0.64f1), URP
- Meta XR All-in-One SDK 201, OpenXR, Meta XR Audio
- 대상 기기: Meta Quest 3 (핸드트래킹 전용)

전체 패키지 목록은 `ProjectInfo/manifest.json`에 있습니다.

## 저장소 구성
```
Scripts/          팀이 작성한 런타임 스크립트
Scripts/Editor/   모델 배치·재질·사운드 연결을 자동화한 에디터 메뉴 (Tools > Subway Setup)
Shaders/          UI·채도 조절·창밖 배경판·객차 질감 셰이더
ProjectInfo/      Unity 버전과 패키지 목록
docs/             README 이미지
```

주요 스크립트

| 스크립트 | 역할 |
| --- | --- |
| SubwayJourney | 운행 시간표 (출발·주행·감속·정차·문 개폐) |
| SubwaySway, SubwayHandles | 객차 흔들림, 손잡이 흔들림 |
| SubwaySoundDirector, SubwayAudioMix | 운행과 연동된 사운드, 최종 믹스 |
| SubwayScenes | 씬 진행, 실제 의자와 게임 좌석 맞추기, 씬별 결과 기록 |
| SubwayOpening, SubwayEnding | 오프닝 연출, 목격자 사진과 엔딩 SNS 게시물 |
| SubwayTexts, SubwayTimerUI | 모든 안내 문구, 타이머 UI |
| SubwayDesaturate | 지금 씬 외 인물 채도 낮추기 |
| NpcReactor, HandIK, PropHolder | 인물 공통 반응, 손 위치 맞추기, 소품 들기 |
| SnackVillain, SellerVillain, PhoneSpeakerVillain, SnoreVillain | 씬 1~4 인터랙션 |

## 포함하지 않은 것
3D 모델, 애니메이션, 사운드, 영상 등 에셋은 라이선스 문제로 이 저장소에 포함하지 않았습니다.
따라서 이 저장소만으로는 프로젝트가 실행되지 않습니다. 플레이는 위 APK를 이용해 주세요.

## 팀 MANIAC
- 이지인 — 팀장, 3D 모델링 및 애니메이션, 결과물 매뉴얼 작성
- 문채린 — 사운드 및 에셋 수집, 데모 영상 제작
- 성예정 — 3D 모델링 및 애니메이션
- 정원형 — 게임 기획 및 구조 설계, VR 전체 개발, 사운드 수집 및 설계, 최종 보고서 작성
- 정희진 —사운드 및 에셋 수집, 프로젝트 제안서 제작

## 크레딧
- 글꼴: Pretendard (SIL Open Font License 1.1)
- 객차 내부 모델: CGTrader "Subway Car Interior HDR"
- 승강장 모델: CGTrader “Subway Station Free low-poly 3D model” 
- 애니메이션: Mixamo (Adobe)
- 지하철 주행·문 소리: 직접 녹음
- 창밖 영상·UI 이미지·인물 모델: 자체 제작
- 그 밖의 에셋과 효과음 출처는 최종 보고서 크레딧을 따릅니다.
