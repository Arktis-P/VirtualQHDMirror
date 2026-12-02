# VirtualQHDMirror

**언어:** [English](README.md) · **한국어** · [日本語](README.ja.md)

VirtualQHDMirror는 Windows의 **가상 QHD(2560×1440) 바탕화면을 실제 FHD(1920×1080) 모니터에 미러링**하고 마우스 입력을 가상 화면으로 전달하는 프로그램입니다.

## v0.23.0 · [출시노트](RELEASE_NOTES_v0.23.0.ko.md)

**지원 환경: Windows 11 x64.** [GitHub Releases](https://github.com/Arktis-P/VirtualQHDMirror/releases)에서 포터블 ZIP과 SHA-256 체크섬을 제공합니다. ZIP을 풀고 세 실행 파일을 같은 폴더에 유지한 채 `VirtualQHDMirror.exe`를 실행하세요. .NET 8 런타임은 포함되어 있으며 미서명 앱이므로 Windows 게시자 경고가 표시될 수 있습니다.

이번 v0.23.0 초기 배포는 ZIP 전용입니다. 이전 [v0.22.0 릴리스](https://github.com/Arktis-P/VirtualQHDMirror/releases/tag/v0.22.0)의 앱 설치형 및 포터블 패키지도 계속 사용할 수 있습니다.

## 빠른 시작

1. 앱을 실행하고 **Virtual Display Setup**에서 가상 모니터 상태를 확인합니다.
2. 가상 QHD가 없으면 **Get driver**로 외부 [ge9/IddSampleDriver Releases](https://github.com/ge9/IddSampleDriver/releases)를 열어 설치 방법·서명·보안 사항을 확인합니다.
3. 호환 드라이버에서 2560×1440 가상 모니터를 설정합니다.
4. **Recheck**를 눌러 가상 소스와 실제 대상을 확인하고 **Start Mirror**를 누릅니다. 드라이버 설정 변경 전에는 미러링을 종료합니다.

호환 가상 QHD 드라이버는 별도로 필요합니다. VQM은 드라이버 동봉·자동 설치, 인증서 추가, Secure Boot 해제 또는 테스트 서명 모드 활성화를 하지 않습니다.

## 주요 기능

- QueryDisplayConfig 기반 물리·가상 모니터 탐색, 설정 안내 및 Recheck.
- D3D11 Desktop Duplication 및 대상 모니터 VSync 기반 출력, GDI 폴백.
- Portal 기반 입력, 논리 커서 이동, 커서 영역 복구, 모니터 간 드래그.
- 일시적인 오류 및 Windows 데스크톱 전환 이후 캡처·출력 자동 복구.
- Windows 화면 캡처 중 입력 제어권 반환 및 종료 후 Portal 자동 복귀.
- Windows 로그인 시 자동 시작 옵션.

| 단축키 | 동작 |
| --- | --- |
| Win+Shift+S | Windows 화면 캡처 |
| Ctrl+Alt+F10 | 수동 캡처 입력 전환(사용 후 다시 눌러 복귀) |
| Ctrl+Alt+F9 | 렌더링 모드 전환 |
| Ctrl+Alt+F12 | 미러링 종료 |

## 소스에서 빌드 및 실행

Windows에 .NET 8 SDK를 설치하고 저장소 루트에서 실행합니다.

```powershell
.\build.cmd
.\run.cmd
```

정식 배포용 패키지는 다음과 같이 빌드·실행합니다.

```powershell
.\build-release.cmd
.\run.cmd release
```

`build.cmd release`도 동일한 배포용 빌드 명령입니다. v0.23.0 결과물은 `artifacts/release/v0.23.0/win-x64/`에 생성되며 상위 폴더에는 ZIP과 체크섬이 생성됩니다. `VirtualQHDMirror.exe`, `VirtualQHDMirror.Session.exe`, `VirtualQHDMirror.ElevatedHelper.exe`를 같은 폴더에 유지하세요.

`run-legacy.cmd`는 직전 안정 버전을 재빌드 없이 실행합니다. 기존 패키지가 없다면 v0.22 ZIP을 `artifacts/release/v0.22/win-x64/`에 풀어 두세요. 버전을 전환하기 전에 기존 앱과 미러링을 종료합니다. 실행 스크립트는 자동 빌드하지 않습니다. 버전 설정은 `scripts/versions.json`에서 관리하며, 소스 변경을 시험할 때는 명시적으로 다시 빌드합니다. `artifacts/`는 Git에서 제외됩니다.

## 제한 사항 및 참고 문서

QHD(2560×1440) 소스와 물리 모니터를 한 쌍 선택합니다. 4K 지원은 후속 개발로 이관했습니다. 일부 모니터 구성 변경이나 타사 캡처 오버레이에서는 수동 복구가 필요할 수 있습니다. VQM 자체 IDD는 미서명 연구용 소스로 배포 앱에 포함하지 않습니다. 기존 버전은 `archive/`에 보관하며 명시적 승인 없이 GitHub Actions를 사용하지 않습니다.

[드라이버 정책](docs/DRIVER_RELEASE_STRATEGY.md) · [이전 출시노트](RELEASE_NOTES_v0.22.ko.md) · [타사 라이선스 공지](THIRD_PARTY_NOTICES.md)

[영어 출시노트](RELEASE_NOTES_v0.23.0.md) · [한국어 출시노트](RELEASE_NOTES_v0.23.0.ko.md) · [일본어 출시노트](RELEASE_NOTES_v0.23.0.ja.md)
