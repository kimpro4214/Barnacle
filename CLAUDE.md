# Barnacle (따개비 따는 게임) — Claude Code Instructions

For any game-development task, load the `router` skill first and follow the skill it points to.

> Note: Claude Code reads `CLAUDE.md` when present (and ignores `AGENTS.md`), so keep this file synchronized with `AGENTS.md`. Project-local skills for Claude Code live in `.claude/skills/`.

---

## 1. Project Overview (Master GDD Summary)

- **Source GDD (Notion):** `https://app.notion.com/p/43a154d1993c802291c7e96706ed4791`
- **Concept:** 맨손과 낡은 헤라로 시작해 고압 장비와 수중 청소 봇 군단을 이끌며, 수중 구조물과 거대 생물에 뒤덮인 수억 개의 따개비를 쓸어내는 **1인칭 3D 수중 작업형 인크리멘탈 게임**
- **Target Platform & Scope:** PC (Steam), 10시간 플레이 타임 (메인 엔딩 8~10h, 도전과제 100% 12h), $2.99 (3,300원), 다국어 지원 예정 (한/영/일/중)
- **Engine & Pipeline:** Unity `6000.7.1f1` · URP (Universal Render Pipeline) · New Input System (`Assets/InputSystem_Actions.inputactions`)
- **Visual Style:** Stylized Low-Poly / Semi-Toon 3D — 칙칙한 따개비 아래 선명한 원색 표면을 드러내는 Before/After 청소 쾌감 극대화

### Core Loops (5-Bay Open Harbor & Dock HQ Architecture — `Assets/Barnacle/`)
- **하나의 넓은 항구 오픈 베이 (Single Expansive Harbor Bay):** 중앙/입구 **메인 목재 부두 + 업그레이드되는 부두막(Dock HQ Lv.1→Lv.5)**에서 바다로 뻗은 5개 구역(잠금 부표 게이트로 구분)이 눈앞에 펼쳐진다.
  - **Bay 1 (HQ Lv.1 시작):** 목재 부두 원기둥(원기둥 120개) + 소형 요트(200개, 맨손 시작, 손 모델 미표시)
  - **Bay 2 (HQ Lv.2):** 대형 어선/화물선(12K 스케일) + 현장 납품 부표 + 자동화 로봇 해금
  - **Bay 3 (HQ Lv.3):** 초대형 컨테이너 화물선(500K 스케일) + 강철 부두 기둥 + 크레인 HQ
  - **Bay 4 (HQ Lv.4):** 침몰 심해 잠수함(22M 스케일, 발광 결정 따개비) + 창고 HQ
  - **Bay 5 (HQ Lv.5):** 외해 고대 리바이어던 거대 고래(10B/100억 스케일, 황금 암초 군집) + 메가 항구 터미널 HQ
- **단기 루프:** 부두 경사로/사다리에서 입수 → 따개비 박리(물속에 물리 픽업으로 튕겨 떠다님) → **다가가서 자석 반경으로 직접 줍기** → 완만한 경사로 또는 부두 사다리(`[E]`)로 올라와 납품 호퍼에 자동 정산 → **정비공 상인(`KayKit Engineer`, `[E]`)**에게 도구·스탯·부두막 HQ·구역별 자동화 봇(Cleaner Bot / Collector Drone) 구매
- **수동 출항 승인 루프:** 100% 정화 시 절대 강제 컷신으로 끊지 않는다. 플레이어가 남은 픽업을 모두 주워 팔고 부두의 **출항 승인 벨(`[E]`)**을 직접 눌렀을 때만 **Cinemachine 출항/입항 컷신 + 뱃고동 + 완료 보너스**가 재생된다.

### Controls (Keyboard/Mouse + Full Gamepad Support)
| Action | Keyboard / Mouse | Gamepad | Notes |
|---|---|---|---|
| 3D 수중 유영 | `W / A / S / D` | Left Stick | 카메라 기준 3D 이동, 저관성 쾌적 조작 |
| 수직 상승 / 하강 | `Space` / `Left Ctrl` | `A` / `B` (or `R1`/`L1`) | 수중 고도 조절 |
| 가속 유영 (부스터) | `Left Shift` | `L3` | 업그레이드 해금, 산소 소량 추가 소모 |
| 주 작업 (긁기/분사) | `LMB (Hold)` | `RT` | 누르고 있으면 연속 작업 (클릭 피로 방지) |
| 보조 / 펄스 스캔 | `RMB` | `LT` | 남은 따개비 하이라이트 및 특수 스킬 |
| 도구 교체 | `1~5` / `Wheel` | D-Pad Left/Right | 5단계 도구 퀵 전환 |
| 봇 배치 / 회수 | `Q` / `E` | `X` / `Y` | 바라보는 표면에 청소 봇 부착 |
| 작업선 빠른 귀환 | `R (2s Hold)` | `Select (Hold)` | 바지선 상점으로 즉시 복귀 |

- **표면 보정(Soft Lock):** 작업 표면 근접 시 미세 보정으로 수중 조준 스트레스 완화
- **저스트레스 페널티:** 게임 오버 없음. 산소 0 시 비상 부상하며 **이번 잠수의 미납품 수거망 적재량 15%만 유실** (골드·장비 유지)
- **카메라:** 1인칭 기본 FOV 85° (75°~105° 설정 가능), 마스크 프레임 Off 옵션, 0.02초 마이크로 셰이크, 구역 100% 완료 시 3초 전체 줌아웃 연출

### Progression & Content
- **5 Zones (10h Pacing):**
  1. **Zone 1 — 낡은 목재 부두** (5,000개 · 0~1.5h): 수동 기초, 산소/수거망, 브러시
  2. **Zone 2 — 노후 원양어선 선체** (150,000개 · 1.5~3h): 고압 워터젯, 흡착 청소 봇, 펄스 스캔
  3. **Zone 3 — 초대형 컨테이너선** (5,000,000개 · 3~5h): 초음파 캐논, 수거 드론, 봇 시너지 트리
  4. **Zone 4 — 침몰한 심해 잠수함 & 유적** (200,000,000개 · 5~7.5h): 심해 헤드램프/수압 슈트, **프레스티지(진주 코어)**, 바지선 음파 타워
  5. **Zone 5 — 고대 거대 고래(리바이어던)** (10,000,000,000개 · 7.5~10h): 와류 하베스터, 자율 군단 풀가동, 엔딩 & 무한 모드
- **Tools (5 Tiers):** 녹슨 쇠헤라 → 회전 와이어 브러시 → 고압 수중 워터젯 → 초음파 캐비테이션 캐논 → 심해 와류 하베스터
- **Barnacles & Gimmicks:** 일반 따개비, 갑옷 따개비, 진주 따개비(50배 가치 + 10초 작업속도 2배 버프), 가스 성게(1초 뒤 연쇄 폭발), 도망치는 기생 게(포획 보너스)
- **Automation Units (4):** 흡착 클리너 봇, 수거 드론, 기계 닥터피쉬 군단, 바지선 음파 타워
- **Economy:** 일반 업그레이드 비용 `Cost(n) = Base * r^n` (`r = 1.15 ~ 1.25`), 도구 티어·자동화 시너지는 곱연산 배율, 큰 숫자 축약 표기 (`K, M, B, T`, `double` 이상 정밀도 사용)

### Milestones
1. **Prototype (W1–3):** 3D 수중 이동 + 따개비 1만 개 GPU Instancing 렌더링/파쇄 + 도구 T1~T3 손맛 + 기본 납품/업그레이드 루프
2. **Alpha (W4–9):** 도구 5종, 자동화 4종, 기믹, 5개 구역, 프레스티지, 전체 HUD, 세이브/로드
3. **Beta (W10–14):** 10시간 밸런싱, 최종 아트(물 셰이더, 조명, 오염 마스크), ASMR SFX 폴리싱, 60FPS 최적화
4. **Release (W15–16):** Steam 스토어·SteamPipe 배포, Zone 1 데모, 4개국어 로컬라이징

---

## 2. Architecture & Technical Rules

1. **Mass Barnacle Rendering (60 FPS Non-Negotiable):**
   - **절대 따개비 1개당 개별 `GameObject`를 대량 생성하지 않는다.**
   - **GPU Instancing (`Graphics.RenderMeshInstanced` / `RenderMeshIndirect` + ComputeBuffer) + 공간 분할(Octree / Chunk)** 구조를 사용한다.
   - 따개비 제거 시 표면 텍스처의 **오염 마스크(Dirt Mask)**를 함께 갱신해 잔여감을 제거한다.
2. **Data-Driven Design:**
   - 도구 티어, 따개비 타입, 업그레이드 테이블, 구역 설정, 자동화 유닛 스펙은 모두 `ScriptableObject` 에셋으로 관리한다.
   - 재화·따개비 카운터는 Zone 5(100억+) 및 무한 모드를 고려해 `double`(또는 큰 수 래퍼)을 사용한다.
3. **Zero-GC Hot Loops & Pooling:**
   - `Update` / `FixedUpdate` / 박리·수거 루프에서 힙 할당을 피한다. 파편, 파티클, 플로팅 텍스트(`+1,250G`)는 오브젝트 풀링을 사용한다.
4. **ASMR Audio Discipline:**
   - 연속 박리 시 미세한 피치 상승(Combo Pitch Escalation) 적용.
   - 대량 수거·연쇄 폭발 시 오디오 클리핑 방지를 위해 **Voice Limiting(동시 발음 수 제한)** 및 수중 Low-Pass 필터를 적용한다.
5. **UI / HUD Structure:**
   - 좌상단: 골드 / 진주 코어 / GPS | 중앙 상단: 구역명·남은 따개비·정화율 바 | 우상단: 활성 버프·배치 봇 수
   - 중앙: 크로스헤어 + 대상 내구도 링 | 좌하단: 산소(청록)·수거망(주황) 게이지 | 우하단: 1~5 도구 퀵슬롯·`R` 귀환 힌트
   - UI 이벤트 기반 갱신(매 프레임 문자열 생성 금지), 키보드/게임패드 포커스 지원.

---

## 3. Unity CLI & Editor Workflow

- **Always prefer `unity command` (via `com.unity.pipeline`) over hand-editing `.unity`, `.prefab`, or `.asset` YAML** whenever the Unity Editor is open.
- Pin the project explicitly if multiple Editors are running: `--project-path C:\Users\JUNGLE\Barnacle`.
- Before driving the Editor:
  1. Run `unity status --project-path C:\Users\JUNGLE\Barnacle --format json` to confirm `ready`.
  2. Save the console cursor via `unity command console status` (never run `console clear`).
- After editing C# scripts or scenes:
  1. Trigger/confirm compilation (`unity recompile` or `unity command script recompile`).
  2. Check for zero new errors: `unity command console get -- --since <cursor> --level error`.
- Respect `.meta` / GUID discipline: never move, rename, or delete Unity assets without their `.meta` files.

---

## 4. Git & Commit Rules (STRICT)

- **Commit Message Format:** Conventional Commits + 한글 설명 형식을 따른다. (예: `feat: 수중 3D 유영 이동 구현`, `fix: 따개비 파쇄 판정 오류 수정`, `perf: GPU 인스턴싱 청크 컬링 최적화`, `refactor: ...`, `docs: ...`, `chore: ...`)
- **NEVER add `Co-authored-by` trailers to any commit message.** Do not include `Co-Authored-By: Claude ...` or any other co-author trailer in commits.
- **Remote:** `origin` → `https://github.com/kimpro4214/Barnacle.git` (`main` branch).
- Before pushing or switching branches with the Editor open, use `unity vcs status` / `unity vcs doctor` to catch missing `.meta` files or broken references.
- Never commit `Library/`, `Temp/`, `Logs/`, `UserSettings/`, `*.csproj`, or `*.slnx`.

---

## 5. Installed Skills (`.claude/skills/`)

Project-local game-development skills live in `.claude/skills/` (mirrored in `.agents/skills/`), curated exclusively for 3D Unity Steam development from `awesome-gamedev-agent-skills` (27 skills), alongside Unity's official `using-unity` / `unity-cli` skills:

- **Router:** `router`
- **Unity 3D:** `unity-csharp-scripting`, `unity-input-system`, `unity-physics`, `unity-animation`, `unity-scriptableobjects`, `unity-navmesh`, `unity-build-pipeline`, `unity-build-size`
- **Disciplines:** `game-visuals`, `create-game-assets`, `game-feel`, `camera-systems`, `input-systems`, `physics-tuning`, `level-design`, `game-ui-ux`, `audio-design`, `shader-programming`, `game-ai`, `procedural-gen`, `save-systems`, `performance-optimization`
- **Workflows:** `game-loop`, `prototype-fast`, `steam-publish`, `game-docs`
- **Official Unity Skills:** `using-unity` (`unity-cli`, `unity-pipeline`, `urp-postprocessing`, `create-ui`, `light-scene`, `optimize-audio`, `localize-unity-project`, `shader-graph-create-custom-node`, `project-auditor-fixes`, etc.)
