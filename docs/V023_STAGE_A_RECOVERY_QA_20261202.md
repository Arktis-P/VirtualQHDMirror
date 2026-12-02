# v0.23.0 — A 단계 원격 소스 체크포인트 (2026-12-02)

판정: **A_SOURCE_READY_FOR_WINDOWS_QA**. P0는 사전 조사/설계 완료. A=오버레이/캡처 세션 복구, B=캡처 UI 커서/입력 양보, C=4K, D=통합/출시. 이번에는 A만 먼저 구현했다. 기존 공개 v0.22.0 및 main은 유지한다.

## 변경
- D3D11 렌더 스레드: 실행 중 오류 시 기존 렌더러를 같은 스레드에서 정리하고 장치/출력/duplication/swap chain 재생성. 250ms→최대 5s 백오프, 종료 요청 확인. 알려진 데스크톱 전환 HRESULT는 계속 재시도, 그 외 반복 오류는 6회 후 기존 GDI 폴백. 첫 프레임 타임아웃은 오류로 종료하지 않음. 복구 성공은 실제 프레젠트 이후 로그에 기록.
- 세션: UOI_IO 입력 데스크톱 확인(100ms 제한), 비활성 시 Portal 상태/프레임 요청 중단, 보호 데스크톱에서 커서 강제 이동 금지. 복귀 후 VQM 소유 clip에 한해 해제하고 렌더링 재개.
- GDI: 일시적 데스크톱 전환 중 실패 누적 중지, 활성 데스크톱에서는 간격을 둔 DC 재생성과 제한된 재시도. 영구 오류 종료 가드는 유지.
- 기존 동작/설정/패키지 버전 및 드라이버 변경 없음. B의 일반 캡처 오버레이 감지와 입력 양보는 후속 단계.

## 로컬 검증 (Windows)
기존 VQM 세션과 설정 창을 종료한 뒤 저장소 루트에서:
```powershell
git fetch origin
git switch gpt/workspace
git pull --ff-only origin gpt/workspace
dotnet build .\VirtualQHDMirror.sln -c Debug
if ($LASTEXITCODE -eq 0) {
    $env:VQM_REPO_ROOT = (Get-Location).Path
    & .\src\VirtualQHDMirror.App\bin\Debug\net8.0-windows\VirtualQHDMirror.exe
}
```
기존 설치 실행 파일 또는 run-v022.cmd는 이전 패키지를 사용할 수 있으므로 QA에 사용하지 않는다. 실기기 시험:
1. 일반 알림/문제의 알람을 열고 닫기 각각 3회; 화면 갱신/세션 유지 확인.
2. UAC 동의창 취소, Win+L 후 잠금 해제 각각 3회; 종료 후 5초 내 자동 복귀 목표. 보호 화면 자체 캡처는 기대하지 않음.
3. 커서/클릭/휠/드래그, 모니터 경계 및 Ctrl+Alt+F12 종료 확인. GDI 강제(`$env:VQM_RENDER_BACKEND='gdi'`, 재실행)도 동일 확인; 시험 후 환경 변수 제거.
4. 실패 시 `%LOCALAPPDATA%\VirtualQHDMirror\logs\native-session.log`의 CaptureRecovery, CursorDiag, D3D11 stats 및 시나리오/발생 시각 전달. 로그는 재시작 전에 복사.

## 검증 및 HOLD
원격 소스 수정/치환 앵커 확인만 수행. Windows .NET 빌드, 실제 HRESULT 전달 방식, UOI_IO 동작, 실제 문제 오버레이, 성능/커서 QA는 NOT_RUN. GitHub Actions 미사용. 동일 크기/동일 디스플레이 소스 복구 우선; 토폴로지 재배치/해상도 변경은 아직 보장하지 않음. 보호 화면 전환 시 마지막 정상 프레임이 잠시 남을 수 있으며 별도 가림 정책 미구현. B/C/D 미착수. 다음 체크포인트: A 로컬 빌드·재현 검증 후 B 입력 소유권 변경.
