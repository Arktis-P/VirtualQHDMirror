# v0.23.1 — 4K 미러링 개발 계획 (2026-12-02)

상태: **V0231_P0_SOURCE_AUDIT_READY / C_IMPLEMENTATION_NOT_STARTED**.
기준: 공개 태그 v0.23.0 (`fdbd738`), A/B 마감 main `e0a43d3`. 기존 gpt/workspace를 main 이후로 fast-forward하여 재사용. 이번 체크포인트는 사전 조사, 계획 및 개발 버전/폴백 전환만 수행한다. main, v0.23.0 릴리스, 기존 드라이버 및 실제 Windows 설정 불변.

## 1. 범위와 기본 설계 (제안, 후속 사용자 QA로 확정)

- 핵심 목표: 가상 UHD 3840×2160 화면을 기존 물리 FHD 1920×1080 모니터로 축소 미러링. 16:9 → 16:9; 물리 4K 모니터는 필요하지 않다.
- 기존 QHD 2560×1440 → FHD 기본값 및 기존 한 세션 한 쌍 구조 유지. 4K는 사용자가 가상 소스/모드를 명시적으로 선택할 때만 사용. 혼합 QHD/4K 가상 모니터 목록은 구분 표시하고 물리/가상 오분류 금지.
- 물리 QHD 출력, 비16:9, 5K/8K, 독립 다중 동시 세션, 자동 해상도 변경은 이번 필수 범위 아님. 별도 확장 후보. v0.14.1 레거시 엔진은 기존 용도만 유지.
- 기존 ge9 호환 드라이버 우선. upstream option.txt 예시에 3840, 2160, 60 존재하나 설치된 버전의 실제 모드 노출 여부는 별개. 미서명 VQM 자체 IDD 빌드/설치, 드라이버 재설치/서명 정책 변경 불필요.
- Windows 소스 주사율(30/60Hz)과 VQM 출력 프레임 정책(30/60 FPS)은 서로 다름. 소스 60Hz만 노출될 경우 60Hz 모드에서 VQM 30 FPS 먼저 평가 후 60 FPS 평가. 현재 활성 Portal의 continuous presentation은 VSync 경로이므로 Fixed30이 실제 30 FPS를 강제하는지 검증 필요; 임의 가정 금지.

## 2. 실제 소스 조사 결과

| 구성 | 확인 사항 | 변경 방향 |
|---|---|---|
| Core/Displays/DisplayModels.cs, DisplayDiscoveryService.cs | IsQhd, VirtualQhdCandidates, topology가 2560×1440 기준. 물리 FHD도 고정. | IsUhd4K 및 지원 소스 모드 정책 도입, QHD 기존 의미/호환 유지. 선택 상태와 추천/용량 계산이 일치하도록 설계. |
| DriverManager/DriverModels.cs, DriverEnvironmentProbe.cs | ActiveVirtualQhdCount, IncludesQhd2560x1440, config mode lines. | 모드 광고/실제 활성 상태를 구별. 4K count와 supported-source count 분리. |
| DriverManager/VirtualDisplaySetupEvaluator.cs, DriverConfigurationPlanner.cs | 4K만 있으면 QHD 없음으로 오류/재시작/증설 권고 가능. | 4K 활성 시 준비 완료로 평가; QHD 전용 카운터나 호환 helper 계약의 의미를 몰래 변경하지 말고 읽기/변경 계약 함께 검토. 불필요한 드라이버 변경 금지. |
| App/MainWindow.xaml(.cs) | QHD source 라벨, VirtualQhdCandidates 기반 ComboBox, QHD 안정화 대기. | QHD/4K 모드 명시, 소스별 해상도 표시, native만 4K 허용, 준비 상태/Start 버튼 일관성. |
| Session/Program.cs, D3D11MirrorRenderer.cs, Core/Rendering/GdiMirrorRenderer.cs | 실제 endpoint width/height 전달, 일반적인 스케일링. | 4K 실제 텍스처/소스 크기 일치 검사 및 자원 수명 검증. 재연결 시 크기/좌표 불일치 안전 처리. |
| Core/Input/PortalInputGeometry.cs, PortalInputController.cs | 실제 Source/Destination 사각형 비례 매핑. | 2:1 배율, 음수 좌표, DPI 및 모든 가장자리·드래그·커서 hotspot 검증. |
| A/B 복구 경로 | v0.23.0 사용자 수락. | QHD/4K에서 알림/UAC/잠금/캡처 재검증; 보호 화면 캡처 우회 금지. |

4K는 QHD 대비 픽셀 수 2.25배(8,294,400 vs 3,686,400). BGRA 한 프레임 약 31.64 MiB vs 14.06 MiB; 4K60의 이론적 1회 전체 복사량 약 1.85 GiB/s. 실제 GPU 복사/렌더링/CPU 부하는 측정 필요. 물리 FHD 출력 자체는 4K 텍스처보다 작다.

## 3. 단계

| 단계 | 작업 | 완료 기준 |
|---|---|---|
| P0 | 소스/드라이버 조사, baseline/폴백 준비 | 본 계획과 설치된 드라이버 모드 확인. 사전 조사 외 기능 변경 없음. |
| C1 | 4K 소스 정책/탐색, 모드 정보 | QHD/4K/혼합/미지원 fixture, 정확한 추천 및 카운트; 읽기 전용 모드 확인(필요 시 EnumDisplaySettingsW). |
| C2 | 준비 상태·UI·선택·시작 계약 | 4K-only도 Ready, QHD 기본 유지, 명시적 4K 선택, 레거시 엔진 차단, 불필요한 driver restart/count increase 방지. |
| C3 | 렌더링/Portal/복구 및 진단 | 실제 소스 크기 기반 경로, 정상 스케일/입력/커서, A/B 회귀, 안정적인 실패 처리, source Hz와 output FPS/프레임 비용 구분. |
| C4 | 통합 Windows QA | 사용자 승인 시 1회 Debug 빌드, QHD 기준 측정 후 4K 30→60 FPS 시험, 다중 모니터 토폴로지 확인. 불합격 시 필요한 부분만 수정 후 재검증. |
| D | v0.23.1 마감 | 사용자 수락, 단일 릴리스 빌드, README/릴리스 노트 3개 언어, main 병합, ZIP+SHA-256 발행. |

C1–C3은 원격 소스 구현/정적 검사/테스트 소스 작성으로 진행 가능. 중간 단계 자동 빌드 금지. C4 실기기 PASS 전 4K 지원 완료 판정 금지. P0 로컬 모드 확인은 빌드 없이 가능.

## 4. 사용자가 미리 할 것 (Windows, 빌드 불필요)

1. 기존 VQM을 종료. 현재 가상 모니터 설정(해상도, 배율, 주사율, 배치) 캡처. v0.23.0 패키지 `artifacts/release/v0.23.0/win-x64/` 보존. 필요 시 기존 ZIP 풀기.
2. 설정 → 시스템 → 디스플레이에서 정확한 가상 모니터를 식별. 디스플레이 해상도 목록에 3840×2160 있는지 확인. 고급 디스플레이에서 해당 모드/주사율 확인. 기존 물리 모니터에는 변경하지 말 것.
3. 읽기 전용 PowerShell:
```powershell
$p = [Environment]::GetEnvironmentVariable('IDD_SAMPLE_DRIVER_CONFIG','Machine')
if ([string]::IsNullOrWhiteSpace($p)) { $p = 'C:\IddSampleDriver\option.txt' }
if (Test-Path -LiteralPath $p) {
    Get-Content -LiteralPath $p | Select-String '^\s*(2560\s*,\s*1440|3840\s*,\s*2160)\s*,'
} else { Write-Host "Config not found: $p" }
```
4. 이미 4K 모드가 있으면 Windows에서 가상 모니터만 잠깐 3840×2160으로 전환 가능한지 확인 후 2560×1440으로 복원. QHD 앱이 4K 소스를 거부하는 것은 현재 정상. 확인 결과(4K 선택 가능 여부, 표시되는 Hz, 구성) 기록. 모드가 없으면 config 변경/driver restart에 앞서 원인 확인 및 별도 승인. 파일 백업 및 QHD 모드/모니터 수 보존. 4K가 없어도 C1–C3 구현 준비는 가능.

## 5. 통합 QA 기준

- QHD 기존 성공 흐름: 모니터 검색, Start/Stop, 로그인 시작 옵션, 알림/UAC/Win+L, 캡처, 클릭/휠/드래그, 경계 이동. 기존 physical+virtual 배치 유지.
- 4K→FHD: 16:9 전체 표시, 글자/커서/클릭 위치 정확, 4개 모서리 및 중앙 좌표, 창 드래그, 정상 캡처, 정지 후 QHD 복원. DPI 100/125/150% 중 실제 지원 환경에서 확인.
- 30 FPS 및 60 FPS 출력 목표를 각각 10분 측정(실제 제공되는 source Hz 별도 표기). 실제 present 횟수/초, frame time/지연 체감, CPU/GPU/VRAM, 메모리/핸들 증가, frame recovery. 주사율/프레임 제한이 실제로 달성되지 않으면 수치와 이유를 구분. 한 번에 세션 하나; 내장+물리 외부+가상 환경에서 확인. 4K 60 불가 시 30 지원 범위 및 출시 결정은 사용자에게 명시.
- QHD 기본 회귀나 4K 좌표/복구 실패는 마감 차단. 안전한 재시작/수동 QHD 선택, 이전 패키지 run-legacy 제공. 부하가 크면 실제 측정 결과를 보고 목표 조정. 이 계획에서 성능 수치 PASS 보장하지 않음.

## 6. 버전/작업 규칙

- `scripts/versions.json`: developmentVersion=0.23.1, legacyVersion=0.23.0, legacyReleaseTag=v0.23.0. 기존 build.cmd/run.cmd/run-legacy.cmd 재사용, 새 버전별 런처 금지.
- README의 공개 버전 및 v0.23.0 릴리스는 이번 kickoff에서 변경하지 않는다. UI 개발 버전 표기만 업데이트. 빌드/CI/드라이버 변경/실제 Windows 설정 변경 없음.
- P0 조사 근거: upstream https://github.com/ge9/IddSampleDriver/blob/master/option.txt ; config override https://github.com/ge9/IddSampleDriver/releases ; Microsoft EnumDisplaySettingsW https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-enumdisplaysettingsw ; 기존 `docs/V022_FOLLOWUP_OVERLAY_RECOVERY_4K_PLAN_20261202.md`. upstream example is not proof of installed driver support.
