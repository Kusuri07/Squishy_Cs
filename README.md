# Squishy (Unity 6 / C# 포트)

웹판 [Squishy](https://github.com/Kusuri07/Squishy)(`elastic-2d/index.html`)를 Unity 6 C# 으로 옮긴 버전. 같은 XPBD 솔버, 같은 영역(region) 컴플라이언스 모델, 같은 멀티-버텍스 잡기 가중치, 같은 JSON 프로젝트 포맷.

## 요구사항

- **Unity 6.0 LTS (`6000.0.x`)**. 다른 버전을 쓰려면 `ProjectSettings/ProjectVersion.txt`를 그 버전으로 수정.
- 별도 패키지 의존성 없음 — 코어 모듈(IMGUI, ImageConversion, JsonSerialize)만 사용.

## 첫 실행

1. Unity Hub → **Add → Add project from disk** → `C:\Users\user\Desktop\Squishy_Cs` 선택.
2. Unity가 처음 열리면서 `ProjectSettings/`, `Library/` 등을 자동 생성 (1~2분).
3. 빈 씬에서 메뉴 **GameObject → Squishy → Create Squishy Object** 클릭.
   - 자동으로 `Squishy` GameObject(SquishyController + SquishyHUD)와 정사영(orthographic) Main Camera가 생성됨.
4. 인스펙터에서 `Source Texture`에 PNG/JPG를 끌어다 놓는다 → 씬 뷰에 메시가 즉시 보임.
5. **Play** → 마우스 드래그로 늘리기.

## 영역 그리기 (편집 모드)

씬 뷰에서:

| 도구 | 동작 |
|---|---|
| `+ Circle` | 드래그하여 원 |
| `+ Rect`   | 드래그하여 사각형 |
| `+ Polygon`| 클릭해서 꼭짓점 추가 → Enter로 완료 / Esc로 취소 |
| `Edit Verts` | 선택된 폴리곤의 점 핸들로 이동 |

영역마다 인스펙터에서 프리셋(볼/코/턱/이마/…) 또는 직접 `edgeC` / `restC` / `maxDragPct` / 색을 지정. 플레이 중에 변경하면 자동으로 `RefreshRegions()`가 호출되어 즉시 반영됨.

## JSON 가져오기 / 내보내기

- 메뉴 **Tools → Squishy → Import Project JSON…** — 기존 웹판이나 본 Unity 빌드에서 저장한 `.json` 을 선택한 GameObject(SquishyController) 에 적용.
- 메뉴 **Tools → Squishy → Export Project JSON…** — 현재 상태(이미지 + 영역 + 설정)를 JSON으로 저장.
- 런타임 HUD에도 같은 동작을 하는 `💾 내보내기` / `📂 불러오기` 버튼 (기본 경로: `Application.persistentDataPath/squishy-project.json`).

JSON 스키마는 웹판과 100% 호환 — 웹에서 export 한 파일을 그대로 불러올 수 있고, Unity에서 export 한 파일도 웹에서 열린다.

## 공개용(view-only) 모드

`SquishyController.ViewOnly = true` 또는:

| 환경 | 켜기 |
|---|---|
| WebGL 빌드 | URL `?view=1` |
| 스탠드얼론 빌드 | 실행 인자 `-view` |
| 에디터 | 인스펙터 토글 |

view-only 모드면 HUD와 씬 뷰 도구는 모두 숨겨지고 마우스 드래그만 가능. 강제로 편집 모드 진입은 `?edit=1` / `-edit`.

## 파일 구조

```
Assets/Squishy/
├── Runtime/
│   ├── Presets.cs            # 프리셋 + BG_EDGE_C/BG_REST_C
│   ├── Region.cs             # RegionData + Contains + RegionQuery
│   ├── ProjectData.cs        # JSON 스키마 (웹판 호환)
│   ├── GridMesh.cs           # 그리드 메시 데이터 생성
│   ├── SoftBody2D.cs         # XPBD 솔버 (port of class SoftBody2D)
│   ├── Grabber2D.cs          # 마우스/터치 → 잡기
│   ├── SquishyController.cs  # 메인 MonoBehaviour
│   ├── SquishyHUD.cs         # 런타임 IMGUI HUD
│   └── ProjectIO.cs          # JSON 저장/불러오기
└── Editor/
    ├── SquishyControllerEditor.cs # 커스텀 인스펙터 + Scene-view 도구
    ├── ProjectImportWindow.cs     # 메뉴: 프로젝트 가져오기/내보내기
    └── SquishyMenu.cs             # 메뉴: GameObject 자동 생성
```

## 웹판과의 차이

- **베지어 패스(path) 영역은 폴리곤으로 단순화됨.** 웹판의 곡선 핸들 편집은 미지원 — 폴리곤 꼭짓점만 지원. 웹판 path 영역을 가진 JSON을 불러와도 곡선이 직선으로 펼쳐지지는 않으므로(웹판 자체에서 export 시점에 anchor 좌표만 저장됨), 정확한 곡선 hit-test는 재현되지 않음. 필요하면 import 후 폴리곤 점을 추가해서 근사하면 됨.
- **자립형 HTML export 같은 자기-복제는 없음** — Unity 빌드는 일반 빌드(WebGL/Standalone) 하면 됨. 빌드 시 view-only 강제는 위 표 참조.
- **에디터의 텍스트 라벨, 미세 이동 키보드 단축키 등은 미구현.** 핵심 시뮬·잡기·영역 정의·저장/불러오기·뷰모드 분리만 포함.

## 라이선스

원본 저장소(Kusuri07/Squishy)의 라이선스를 따름.
