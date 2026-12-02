# VQM v0.23.0 개발 계획 — 시스템 오버레이 복원력, 캡처 입력 및 4K 지원

- 작성: 2026-12-02
- 기준: 공개 v0.22.0 이후 `main`; 현재 단계는 **조사·계획만**, 구현/빌드/드라이버 설치/릴리스는 미실행
- 우선순위: **P0-A 미러링 중단 복구 → P0-B 캡처 도구 커서/입력 복구 → P2 4K 지원**
- 버전 확정(사용자 결정): **v0.23.0**부터 개발. P0 두 문제를 각각 해결·검증한 후 4K를 포함하여 출시한다. v0.22.1 별도 릴리스 계획은 폐기한다. 4K 실기기 검증 실패 시 출시 보류 또는 범위 재결정.

## 1. 현상과 우선 판단

윈도우의 전체 화면 알림/알람/보안 UI가 나타난 뒤 VQM 미러링이 정지하는 현상을 우선 해결한다. *알림 자체가 원인인지*, *데스크톱 전환(UAC secure desktop, Win+L 등)이 원인인지*, *다른 창의 오버레이/최상위 상태 때문에 실제로는 가려진 것인지* 아직 재현·로그로 구분되지 않았다. 세 경우는 다른 해결책이 필요하다.

현재 코드에서 확인한 실제 경로:

- `src/VirtualQHDMirror.Session/D3D11MirrorRenderer.cs` — DXGI Desktop Duplication의 `DuplicateOutput` / `AcquireNextFrame`, GPU 프레젠테이션.
- `src/VirtualQHDMirror.Session/D3D11PresentationLoop.cs` — 렌더러 예외 시 `IsFaulted`로 종료하는 렌더 스레드.
- `src/VirtualQHDMirror.Session/MirrorSessionForm.cs` — D3D11 오류 후 GDI 폴백, GDI 렌더 5회 연속 실패 시 세션 종료. topmost/no-activate 미러 창과 Portal 입력 수명주기 관리.
- 현 구현에는 **일시적인 Desktop Duplication 손실 후 동일 D3D11 경로 재연결을 보장하는 상태 기계가 없다.** 예외가 영구 폴백/종료로 연결될 수 있다. 다만 이번 사용자 증상의 실제 발생 지점은 로그로 확인해야 한다.

Microsoft 문서에 따르면 `AcquireNextFrame`의 `DXGI_ERROR_ACCESS_LOST`는 데스크톱 전환·표시 모드 변경 등에서 duplication interface가 무효화되었음을 뜻하며, 기존 인터페이스는 재사용하지 않고 새로 생성해야 한다. `DXGI_ERROR_WAIT_TIMEOUT`은 정상적인 새 프레임 부재이며 장애가 아니다. `DuplicateOutput`은 secure desktop에 일반 프로세스가 접근할 수 없으므로 **UAC/잠금 화면 자체를 우회 캡처하는 것을 목표로 삼지 않는다**. 해당 UI가 종료된 뒤 기존 사용자 데스크톱 미러링이 자동 복원되는 것이 필수 목표다.

### 1A. 재현·분류 (구현보다 먼저)

동일한 소스/대상 모니터를 유지하고 아래를 각각 3회 수행한다.

| 상황 | 확인할 것 |
|---|---|
| 일반 Windows 알림 토스트, 알림 센터 | 프레임 갱신/창 가림/복귀 여부 |
| 시계 앱 알람(전체 화면 표시 포함), 방해 금지 관련 UI | 알람 열림 중/닫힘 후 캡처 및 입력 여부 |
| UAC 동의 프롬프트(보안 데스크톱 활성 상태) | 프롬프트 종료 뒤 세션 재연결 여부; 프롬프트 내용 캡처 기대 금지 |
| Win+L → 잠금 해제, 사용자 전환 | 동일 세션 복귀 여부 |
| 전체 화면 앱 전환, 해상도·주사율 변경, 디스플레이 잠시 연결 해제 | duplication 재초기화와 모니터 토폴로지 처리 여부 |
| 알림이 있는 동안 창은 살아 있으나 프레임만 정지한 상태 | topmost 가림과 실제 캡처 정지를 분리 |

로그: `%LOCALAPPDATA%\VirtualQHDMirror\logs\native-session.log`에 시간, 시나리오, 캡처 백엔드(D3D11/GDI), HRESULT, 마지막 성공 프레임 이후 경과, source device name/좌표·크기, 대상 창 유효성, 복구 시도 수·결과, Portal 활성 여부를 기록. 개인정보가 들어간 화면 픽셀/알림 본문은 기본 수집 금지. `WaitTimeout`은 장애 카운터에서 제외.

### 1B. 구현 단계 (P0)

1. **명시적인 캡처 상태 기계:** `Running / Suspended / Reconnecting / Fallback / Fatal` 도입. `ACCESS_LOST`, 디스플레이/세션 전환, 장치 제거, 모드 변경, 일시적 UI 오류를 종류별 처리. 확정적인 무효화에는 기존 duplication/프레임/뷰 리소스를 역순 해제; 새 출력 및 장치 재탐색 후 복원.
2. **무한 루프 방지:** 250 ms → 500 ms → 1 s → 2 s → 최대 5 s 정도의 상한 있는 재시도 백오프; 종료 요청 시 즉시 중단. 장시간 잠금에서는 유지 가능한 대기 상태로 두되 CPU 점유/로그 폭주 금지. 복귀 시 이벤트/타이머로 재시도. 성공 시 카운터 리셋.
3. **안전한 표시 정책:** 화면 갱신 불가 시 새 프레임으로 오인하지 말 것. 마지막 정상 프레임의 유지 여부 또는 가림/정지 안내는 사생활 관점에서 비교해 결정(기본값은 민감 내용이 남지 않도록 검정/상태 표시 검토). 원본 알림·보안 화면의 강제 복제 금지.
4. **D3D11↔GDI 폴백 개선:** 일시적 DXGI 오류에 즉시 영구 폴백하지 않고 재연결 기회를 먼저 부여; 실제 영구 장치 실패에서는 GDI 폴백 유지. GDI 5회 실패 종료 규칙은 '보안 데스크톱/잠금 중 일시 캡처 불가'와 분리. 복원 시 GPU 경로 재진입은 모니터·렌더 리소스 상태가 일관될 때만.
5. **윈도우 오버레이·프레젠테이션 점검:** 화면이 *멈춘 것인지*, 미러 창이 가려진 것인지, swap chain `Present` 실패인지 로그로 분리. 필요 시 topmost 상태 및 디스플레이 변경 메시지(`WM_DISPLAYCHANGE`, 세션 알림 등) 수신과 복귀 재적용을 최소 변경으로 추가.
6. **Portal 입력 안전:** 정지/재연결 중 포인터 클리핑/입력 주입을 안전하게 해제하거나 제한; 잠금·보안 UI에서 입력을 강행하지 않는다. 정상 복귀 시에만 Portal 복구, 종료/오류 시 커서가 갇히지 않게 한다.

**수락 기준 (P0):** 일반 알림/알람은 가능한 경우 표시 중에도 미러가 계속 갱신되어야 한다. 시스템 보호 데스크톱(UAC·잠금 화면)에서는 캡처 중단이 허용되지만 **종료/해제 후 5초 이내 자동 복구**를 목표로 한다(환경별 측정·예외 기록). VQM 재실행 불필요, 미러 창 유지, 커서/클릭/드래그 정상, 입력 클립 잔류 없음, 백그라운드 대기 CPU·로그 폭주 없음. 각 시나리오 3/3 복귀, 장시간(30분 이상) 반복 안정성 확인. 기존 v0.22.0 롤백 경로 유지.

## 1C. P0-B — Windows 화면 캡처 중 미러링 화면의 커서 및 영역 선택 복구

### 증상 및 코드 기반 가설

사용자 관찰: 미러링된 화면 위에서 화면 캡처를 시도하면 커서가 보이지 않아 캡처가 어렵다. 노트북의 물리 화면으로 커서를 옮긴 뒤 미러링 화면에 돌아오면 캡처 가능하다. 일반 화면에서 보이는 커서 문제와 캡처 결과물에 커서를 포함하는 기능은 구분하며, 이번 필수 범위는 **캡처 UI 위에서 커서가 보이고 영역을 정상 선택하는 것**이다. 사용한 정확한 캡처 프로그램은 미확인 상태이므로 우선 Windows 기본 캡처(Win+Shift+S)를 재현 후보로 사용한다.

- `docs/V0211_LOGICAL_CURSOR_TOPOLOGY.md`에 따르면 Portal 활성 상태에서는 실제 OS 커서가 숨겨진 가상 소스에 있고, 물리 대상에는 소프트웨어 커서가 표시된다. Portal clip이 풀릴 경우 소스 clip을 복구하며 비활성 상태의 backing guard는 가상 소스 진입을 물리 대상으로 되돌린다.
- `docs/V021_CURSOR_PRESENTATION.md` 및 `D3D11MirrorRenderer.cs`: DXGI 포인터 메타데이터와 셰이더 합성으로 물리 대상 커서를 그린다. 캡처 UI가 미러 창 위를 덮으면 VQM의 합성 커서가 가려질 수 있고, 실제 커서는 여전히 가상 소스에 있을 수 있다.
- `MirrorSessionForm.cs`의 `CursorTimer_Tick`은 Portal.Update, 비활성 backing guard, 외부 드래그 브리지 등을 계속 구동한다. 캡처 UI의 입력 소유권을 양보하는 상태가 있는지 구현 전 추가 확인한다.
- 위 구조는 사용자의 노트북 화면 왕복 우회법과 일치하는 유력 가설이지만, 실기기에서 캡처 UI·OS 커서 좌표·clip·DXGI visibility를 확인하기 전에는 확정하지 않는다. P0-A와 공통 상태 기계를 활용할 수 있으나 두 증상의 원인/수락 결과는 분리한다.

### 재현과 진단

1. Portal 활성/비활성, 미러 대상/다른 물리 화면에서 각각 Win+Shift+S, Print Screen(설정에 따라), 캡처 도구 직접 실행, 취소(Esc), 영역 확정, 반복 실행을 시험한다. 실제 사용자 도구가 확인되면 동일 매트릭스에 추가한다.
2. 캡처 UI의 HWND/PID/클래스, 전경 창·가시성·Z-order, 실제 GetCursorPos/GetCursorInfo 좌표와 표시 상태, 논리 대상 좌표, ClipCursor, Portal 상태, DXGI PointerPosition.Visible, 백엔드 및 프레임 갱신을 시작/종료 전후 기록한다. 이미지나 캡처 내용은 기본 로그에 저장하지 않는다.
3. D3D11 기본과 VQM_RENDER_BACKEND=gdi를 비교하여 입력 소유권 문제와 렌더러 문제를 분리한다. 사용자가 물리 노트북 화면을 왕복하는 경우도 대조군으로 기록한다.

### 해결 우선안: 캡처 UI에 실제 입력 소유권을 일시 양보

- 일반 사용자 데스크톱의 캡처/선택 오버레이 감지 시 Portal을 안전하게 일시 정지하고 VQM 소유 clip을 해제한다. 진입 직전의 가상 소스 위치를 현재 물리 미러 대상의 논리 좌표로 1회 변환해 실제 OS 커서를 이동한다. 연속적인 강제 커서 보정은 하지 않는다.
- 캡처 도구가 실제 OS 커서와 클릭/드래그를 직접 받도록 한다. 양보 중에는 Portal 재진입, backing guard, clip 복원, 외부 드래그 브리지를 중지한다. VQM의 합성 커서도 중복 표시되지 않도록 하되 원본 프레임에 이미 합쳐진 커서는 별도 판정한다.
- 미러링 화면의 렌더링은 가능한 한 계속 유지하고 캡처 UI를 topmost 재설정으로 덮지 않는다. 보호 데스크톱은 P0-A의 안전 정지 정책을 적용하며 커서 이동·입력 주입을 시도하지 않는다.
- 감지 방식 후보: foreground/show/hide WinEvent 이벤트와 제한된 상태 폴링을 조합한다. 실행 파일명 하나나 Win+Shift+S 키 감지에만 의존하지 않는다. 오버레이 종료/취소 시 안정적으로 정상 Portal 상태로 복귀하며, 다른 물리 모니터에서 작업 중이면 자동으로 커서를 빼앗지 않는다.
- 캡처 도구별 감지가 불안정하면 명시적 수동 Portal 양보 단축키를 보조 옵션으로 검토한다(자동 복구의 대체 수락 기준은 아님). 기존 Ctrl+Alt+F9/F12와 충돌하지 않게 한다.
- DXGI 포인터 합성 자체가 문제로 확인되면 포인터 메타데이터/좌표·hotspot 처리를 최소 수정한다. Microsoft 문서상 포인터는 프레임에 포함되거나 별도 메타데이터로 제공될 수 있으므로 무조건 GetCursorInfo 기반으로 이중 합성하지 않는다. Windows Graphics Capture의 IsCursorCaptureEnabled는 해당 API를 사용하는 캡처 세션의 옵션이지 외부 캡처 도구를 일괄 제어할 수 있는 설정이 아니다. 백엔드 교체는 우선안 실패 후 검토한다.

### 수락 기준

- 미러 대상에서 바로 캡처 UI 실행 시 실제 커서가 보이고 영역 선택/드래그가 정상. 노트북 화면 왕복 불필요.
- 캡처 확정 및 Esc 취소 후 각각 Portal 정상 복귀. 반복 10회에서 커서 실종/이중 커서/클립 잔류/좌표 점프 없음.
- 다른 물리 모니터에서도 캡처 가능. 미러 대상 전체 영역·경계·다른 모니터와 걸친 선택을 확인하며, 외부 도구 자체 제한은 별도 기록.
- D3D11/GDI 양쪽 및 기존 클릭·휠·드래그·모니터 경계 이동·세션 종료에 회귀 없음. P0-A 알림/잠금 복구를 재검증.
- 캡처된 이미지에 커서 자체를 삽입하는 기능은 이번 요구사항으로 가정하지 않는다. 별도 필요 시 후속 검토.

### 추가 공식 자료

- Desktop Duplication 포인터 합성: https://learn.microsoft.com/en-us/windows/win32/direct3ddxgi/desktop-dup-api
- GetCursorPos: https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getcursorpos
- Windows 커서 및 GetCursorInfo: https://learn.microsoft.com/en-us/windows/win32/menurc/about-cursors
- Windows Graphics Capture IsCursorCaptureEnabled: https://learn.microsoft.com/en-us/uwp/api/windows.graphics.capture.graphicscapturesession.iscursorcaptureenabled

## 2. P2 — 4K(3840×2160) 미러링 타당성 (P2)

현재 노트북 내장 화면 + 물리 화면 2개 + 가상 QHD 화면 1개의 동시 운용은 사용자가 실기기에서 확인했다. 이것은 **4K 렌더링 성공을 의미하지 않지만**, 다중 디스플레이 토폴로지의 출발점이다. 먼저 **가상 소스 4K → 기존 물리 FHD/QHD 대상으로 다운스케일**하여 테스트한다. 별도 물리 4K 모니터나 케이블 교체를 1차 조건으로 요구하지 않는다.

확인된 코드/문서:

- VQM 앱의 DXGI/D3D11 경로에는 source 크기를 받아 텍스처로 처리하는 구조가 있다. 다만 텍스처 할당, 프레임 지연, GPU 복사량, 커서 정렬, 다운스케일 품질은 4K 실측이 필요하다.
- `docs/V022_STAGE_B_MONITOR_COUNT.md`에 있는 VQM 자체 드라이버 프로토타입은 **기본·목표 모드 2560×1440 @60Hz**, 1–4개 슬롯. 실제 설치 허가·서명·실기기 검증은 미완료. 이를 곧바로 4K 전환하거나 사용자 PC에 설치하면 안 된다.
- 먼저 기존 설치된 **호환 가상 디스플레이 드라이버의 모드 목록**에서 3840×2160이 이미 지원되는지 확인. 없다면 VM/격리 PC에서 드라이버 모드 설정 변경을 조사하되, VQM 프로덕션 서명/설치 이슈와 분리.

### 2A. 실험 순서

1. **Capability probe (무변경):** 설치 드라이버 명칭·버전, 가상 출력 지원 모드(4K/주사율), Windows 표시 스케일, GPU/그래픽 어댑터, 현재 전체 디스플레이 배치와 백엔드 로그 수집. 지원 모드가 없으면 원인만 기록.
2. **4K @30Hz 1차:** 3840×2160 가상 소스를 선택하고 대상은 기존 물리 모니터. 소스/대상 디스플레이 매핑, 기본 창/클릭/드래그, 커서 핫스팟·DPI, 끊김 여부, 10분 안정성 점검.
3. **4K @60Hz 2차:** 30Hz 성공 시 진행. Adaptive/30/60의 실제 프레임 제공량, 입력→화면 반응, 프레임 비용/프레젠테이션 지연, CPU/GPU 사용량 및 GPU 메모리 측정.
4. **다중 모니터 스트레스:** 사용자가 검증한 4개 논리 디스플레이 토폴로지에서 4K 가상 소스 사용, 잠금·알림·해상도 전환 후 복귀 확인. 문제가 나면 4K 단독 소스로 축소해 병목 분리.
5. **자원·품질 최적화는 실측 후:** GPU 텍스처 복사/변환, 필요 시 다운스케일 필터·DPI/마우스 좌표 정밀도만 대상화. 선제적인 새 렌더 엔진 도입·무제한 FPS 확장은 금지.
6. **필요시 별도 드라이버 연구:** 4K 모드 미지원이면 VQM IDD 실험용 프로파일 3840×2160@30/60을 격리 환경에서만 계획. 모드 노출(EDID/IddCx), GPU 할당, 드라이버 안정성, 되돌리기 절차를 독립 검증. 미서명 드라이버를 주력 Windows PC에 설치 금지.

### 2B. 참고 부하·판정

- QHD 2560×1440 = 약 **369만 픽셀**, 4K UHD 3840×2160 = 약 **829만 픽셀** → 픽셀 수 **2.25배**.
- BGRA 8-bit 한 프레임 이론상 약 14.1 MiB(QHD) / 31.6 MiB(4K); 4K 60Hz의 1회 전체 프레임 읽기/쓰기만으로도 약 1.9 GiB/s 규모(추가 복사/프레젠테이션 별도).
- 성능은 GPU·메모리 대역폭·드라이버·확대축소 방법에 좌우된다. 위 수치만으로 지원 여부나 FPS를 보장하지 않는다.

**수락 기준 (P2):** 기본 기능/입력이 4K@30 10분 안정, 4K@60 10분 안정(지원되는 경우)인지를 별도 판정. 4K 미지원 시 원인(드라이버 모드, DXGI 생성, 성능, DPI/입력, 다중 토폴로지)을 분리 기록. QHD 기본 모드는 그대로 유지하고 사용자가 4K를 선택할 때만 활성화; 실패하면 QHD로 복귀.

## 3. 작업 관리·출시 게이트

| 순서 | 작업 | 결과물 | 게이트 |
|---|---|---|---|
| A | P0 재현/진단 수집 | 현상 분류·HRESULT 매트릭스 | 원인 구분 완료 |
| B | P0 캡처/세션 자동 복구 구현 | 오류별 복구 상태 기계·로그·안전한 Portal | 정적 검사 및 Windows 로컬 빌드 |
| C | P0 실기기 반복 QA | 알림/알람/UAC/잠금/모드 변경 증거 | P0-A 수락 후 P0-B 진행 |
| C2 | P0-B 캡처 도구 커서/입력 복구 | 독립 재현·수정·실기기 QA | 두 P0 모두 수락 |
| D | P2 4K 지원 탐색 | 모드/드라이버/자원 조사표 | 기존 QHD 무회귀 |
| E | P2 4K 30→60 및 다중 화면 실험 | 프레임/지연/부하·입력 QA | 4K 수락 후 v0.23.0 출시 준비 |

- 현재 체크포인트는 계획서만 `main`에 기록한다. **소스 수정/빌드/배포/드라이버 설치/릴리스 태그 생성 없음.**
- 실제 구현 시 첫 단계에서 현재 `main` HEAD와 `docs/REPOSITORY_OPERATION_RULES.md`, `AGENTS.md`를 다시 확인한다. 원격 Actions를 돌리지 않는다. 변경 시 정상적인 단일 체크포인트 푸시 정책과 로컬 QA를 따른다.
- 로그 및 QA 보고서에는 재현 환경, 백엔드, HRESULT, 회복 시간, 회귀 테스트 결과, 미검증 항목을 구분한다.

## 조사 근거 (2026-12-02)

Microsoft API 문서는 이번 갱신에서 온라인으로 재확인했다. Desktop Duplication 개요: https://learn.microsoft.com/en-us/windows/win32/direct3ddxgi/desktop-dup-api

- Microsoft, Desktop Duplication API: https://learn.microsoft.com/en-us/windows-hardware/drivers/display/desktop-duplication-api
- Microsoft, `AcquireNextFrame`: https://learn.microsoft.com/en-us/windows/win32/api/dxgi1_2/nf-dxgi1_2-idxgioutputduplication-acquirenextframe
- Microsoft, `DuplicateOutput` / secure desktop 제한: https://learn.microsoft.com/en-us/windows/win32/api/dxgi1_2/nf-dxgi1_2-idxgioutput1-duplicateoutput
- Microsoft, Indirect Display Driver 개요: https://learn.microsoft.com/en-us/windows-hardware/drivers/display/indirect-display-driver-model-overview
- VQM 소스: `src/VirtualQHDMirror.Session/{D3D11MirrorRenderer,D3D11PresentationLoop,MirrorSessionForm}.cs` 및 `docs/V022_STAGE_B_MONITOR_COUNT.md`

## 2026-12-02 — first v0.23.0 closeout decision (supersedes earlier release scope)
Owner confirmed system alert recovery and screenshot operation. A/B accepted for initial v0.23.0 closeout; 4K (C) explicitly remains pending for a later development checkpoint, version to be determined. Initial release packaging retry pending after PowerShell syntax fix. No merge/tag/publish until package verification. P0 = investigation only; A/B = functional implementation. See `docs/V023_CAPTURE_AND_LAUNCHER_FOLLOWUP_20261202.md`.

## 2026-12-02 — A/B closure and next version (current)
- P0 complete; A and B owner QA accepted, release build reported successful, main merged via PR #2 and v0.23.0 publicly published with ZIP and SHA-256 asset. **A/B CLOSED**.
- C (4K mirroring) is carried forward to **v0.23.1**, NOT_STARTED / awaiting owner instruction. Existing 4K investigation and acceptance criteria remain applicable; no implementation, version bump, build or driver changes at this checkpoint.
- For the next start, use latest main and reuse gpt/workspace via fast-forward; preserve v0.23.0 package as the previous stable target. See `docs/V023_CAPTURE_AND_LAUNCHER_FOLLOWUP_20261202.md` for release evidence and handoff.
