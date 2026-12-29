# ModernWarRTS · Polyart 원화와 모델

왼쪽은 디자인 원화, 오른쪽은 Unity에서 게임용 메시를 렌더링한 화면이다. 각 그림은 클릭하면 큰 크기로 볼 수 있다.

| 원화 | Unity 모델 |
| --- | --- |
| [![육군 원화](Concepts/01-Ground.png)](Concepts/01-Ground.png) | [![육군 모델](Models/01-Ground.png)](Models/01-Ground.png) |
| [![해·공군 원화](Concepts/02-Sea-Air.png)](Concepts/02-Sea-Air.png) | [![해·공군 모델](Models/02-Sea-Air.png)](Models/02-Sea-Air.png) |
| [![건물 원화](Concepts/03-Structures.png)](Concepts/03-Structures.png) | [![건물 모델](Models/03-Structures.png)](Models/03-Structures.png) |
| [![배경 원화](Concepts/04-Terrain.png)](Concepts/04-Terrain.png) | [![배경 모델](Models/04-Terrain.png)](Models/04-Terrain.png) |

### 배경 소품

[![소품 8종](Models/05-Props.png)](Models/05-Props.png)

### 추가 병종과 작전 지역

| 지상 병종 | 해상·항공 병종과 요새 | 도심·정글·설원·사막 |
| --- | --- | --- |
| [![기갑과 포병](Models/06-Armor.png)](Models/06-Armor.png) | [![방공함, 무인기와 요새](Models/07-Fleet.png)](Models/07-Fleet.png) | [![지역별 건물과 자연물](Models/08-Biomes.png)](Models/08-Biomes.png) |

### 모델 41종

각 행은 Unity 렌더링의 왼쪽 위부터 오른쪽 아래 순서다.

| 분류 | 개별 GLB 파일 |
| --- | --- |
| 지상 6종 | [보병](Models/Infantry.glb) · [전차](Models/Tank.glb) · [자주포](Models/Howitzer.glb) · [대공포](Models/AntiAir.glb) · [적 보병](Models/RedInfantry.glb) · [적 전차](Models/RedTank.glb) |
| 해상·항공 5종 | [호위함](Models/Frigate.glb) · [적 고속정](Models/Patrol.glb) · [전투기](Models/Fighter.glb) · [공격헬기](Models/Gunship.glb) · [적 공격헬기](Models/RedGunship.glb) |
| 건물·시설 4종 | [본부](Models/HQ.glb) · [보스 요새](Models/Fortress.glb) · [주택](Models/House.glb) · [항만 크레인](Models/Crane.glb) |
| 지형 4종 | [숲길](Models/Meadow.glb) · [강과 돌다리](Models/River.glb) · [해변](Models/Beach.glb) · [부두](Models/Pier.glb) |
| 소품 8종 | [야자나무](Models/Palm.glb) · [침엽수](Models/Pine.glb) · [나무 상자](Models/Crate.glb) · [컨테이너](Models/Container.glb) · [이정표](Models/Sign.glb) · [울타리](Models/Fence.glb) · [바위](Models/Rock.glb) · [돌다리](Models/Bridge.glb) |
| 지상 병종 6종 | [다연장](Models/Rocket.glb) · [복합포](Models/Hybrid.glb) · [중전차](Models/Heavy.glb) · [박격포](Models/Mortar.glb) · [구축전차](Models/Destroyer.glb) · [돌격차](Models/Raider.glb) |
| 함선·무인기·요새 4종 | [방공함](Models/Escort.glb) · [무인기](Models/Drone.glb) · [빙벽 요새](Models/IceFortress.glb) · [폭풍 요새](Models/StormFortress.glb) |
| 지역별 건물·자연물 4종 | [도심 빌딩](Models/City.glb) · [열대우림 나무](Models/Canopy.glb) · [눈 덮인 침엽수](Models/FrostPine.glb) · [사막 탁상지](Models/Mesa.glb) |

### 건물과 자연물, 지형

[건물·자연물·지형 전후 비교](TerrainCompare.html)에서 19개 모델을 같은 각도로 볼 수 있다. 본부를 포함한 19개 GLB의 총 삼각형 수는 58,547개에서 155,248개로 약 2.65배 늘었다. 숲길·강·해변·부두는 여러 소품이 배치된 지형 예시다.

| 모델 | 이전 삼각형 수 | 현재 삼각형 수 | 주요 변경점 |
| --- | ---: | ---: | --- |
| 본부 | 6,550 | 11,074 | 출입 통제 장치, 투광등, 안테나 지지대 |
| 주택 | 2,168 | 7,992 | 기와와 용마루, 벽돌 굴뚝, 창틀 |
| 도심 빌딩 | 1,236 | 3,030 | 발코니, 옥상 급수탱크, 냉각 팬 |
| 항만 크레인 | 1,020 | 2,256 | 도르래, 작업 발판, 트러스 |
| 야자나무 | 988 | 3,277 | 갈라진 잎, 중심 잎맥, 줄기 마디 |
| 열대우림 나무 | 333 | 1,982 | 겹친 잎 무리, 덩굴과 가지 |
| 설원 침엽수 | 273 | 1,296 | 눈 덮인 가지와 늘어진 잎 |
| 사막 탁상지 | 252 | 1,170 | 침식된 암벽과 돌출 지층 |
| 강과 돌다리 | 12,080 | 34,726 | 돌로 쌓은 교각, 강변 자갈과 수풀 |

### 유닛별 삼각형 수

[유닛 전후 비교](UnitCompare.html)에서 이름을 누르거나 좌우 방향키로 이동해 두 버전을 비교할 수 있다. 두 페이지 모두 오프라인에서 열 수 있다.

유닛 한 기당 상한은 삼각형 15,000개다. Unity에서 18개 종류를 양 진영과 1~4등급으로 각각 생성해 144개 조합을 검사했다. 같은 메시를 반복해도 화면에 배치되는 횟수만큼 세며, 자주포의 전개된 지지대와 보스의 포대 네 곳을 포함한다. 아군 보병 GLB는 한 명당 4,490개이고, 실제 분대 세 명은 13,470개다.

| 유닛 | 직전 기본 모델 | 현재 기본 모델 | 양 진영·전 등급 중 최대 |
| --- | ---: | ---: | ---: |
| 전차 | 33,548 | 11,184 | 11,776 |
| 자주포 | 33,290 | 10,426 | 10,482 |
| 다연장 | 34,828 | 12,952 | 13,008 |
| 중전차 | 34,324 | 11,784 | 12,272 |
| 호위함 | 17,422 | 10,130 | 10,166 |
| 방공함 | 20,478 | 12,354 | 12,390 |
| 보스 요새 | 36,233 | 12,857 | 13,601 |

보스의 기본 모델은 해상 요새다. 최대 수치는 폭풍 요새에서 측정했다. 삼각형 상한은 개별 전투 유닛에 적용하며 지형 전체는 별도로 집계한다.


### Unity에서 수정하고 다시 내보내기

게임은 `Assets/Coast/Models`와 `Assets/Coast/Terrain`의 C# 코드로 메시를 만든다. 지형 4종은 전장의 나무와 건축물 등을 작은 장면으로 재구성한 예시다. 실제 전장은 스테이지별로 생성된다.

Unity에서 플레이 모드를 종료하고 **Coast → Export Polyart GLB**를 선택하면 `Art/Models`에 GLB와 렌더링 PNG를 다시 쓴다. 외부 프로그램에서 수정한 모델은 다른 위치에 보관한다.

GLB 2.0 파일은 기본 단계의 유닛과 부품별 회전축을 담는다. 보병은 한 명 단위로 저장했다. 색은 정점 속성 `COLOR_0`으로 저장해서 별도 텍스처가 필요 없다. 포탑 조준, 포신 반동, 회전날개 등은 Unity에서 코드로 움직이며 GLB에 애니메이션 클립은 포함되지 않는다.
