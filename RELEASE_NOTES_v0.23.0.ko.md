# VirtualQHDMirror v0.23.0

**언어:** [English](RELEASE_NOTES_v0.23.0.md) · **한국어** · [日本語](RELEASE_NOTES_v0.23.0.ja.md)

Windows 11 x64 — Windows 시스템 알림 이후 미러링 복구 및 화면 캡처 호환성을 개선했습니다.

## 변경 사항

- **자동 복구:** 일시적 캡처 오류 시 D3D11 캡처·출력 경로를 재생성하며, GDI 폴백도 일정 간격으로 복구를 재시도합니다.
- **시스템 알림:** 비활성·보호 데스크톱에서 Portal 입력을 일시 중단하고 일반 데스크톱으로 복귀하면 재개합니다. 보호 화면 자체는 캡처하지 않습니다.
- **화면 캡처:** Windows 캡처 오버레이(Win+Shift+S 등) 사용 중 커서 및 선택 입력 제어권을 Windows에 반환하고, 종료하면 기존 Portal 동작으로 복귀합니다. 미지원 도구에서는 Ctrl+Alt+F10으로 수동 전환할 수 있습니다.
- **개발 도구:** 재사용 가능한 빌드·실행 스크립트, 통합 버전 설정 및 직전 안정 버전 실행 기능을 도입했습니다.
- v0.22의 외부 가상 모니터 설정 안내, D3D11 + Portal, 화면 간 드래그, GDI 폴백, Windows 로그인 자동 실행을 유지합니다.

## 다운로드

- `VirtualQHDMirror-v0.23.0-win-x64.zip`: .NET 8 런타임 포함 포터블 앱.
- `VirtualQHDMirror-v0.23.0-win-x64.zip.sha256`: SHA-256 체크섬.

압축을 풀고 `VirtualQHDMirror.exe`를 실행하세요. Session과 ElevatedHelper 실행 파일을 같은 폴더에 유지해야 합니다. 이번 v0.23.0 초기 릴리스는 ZIP만 제공하며 신규 Setup.exe는 포함하지 않습니다. [v0.22.0 릴리스](https://github.com/Arktis-P/VirtualQHDMirror/releases/tag/v0.22.0)는 계속 사용할 수 있습니다.

호환되는 외부 가상 QHD 드라이버가 별도로 필요하며 동봉·자동 설치하지 않습니다. 앱은 미서명으로 Windows 게시자 경고가 나타날 수 있습니다. Secure Boot, 인증서 신뢰 및 테스트 서명 설정을 변경하지 않습니다.

## 검증 및 제한 사항

사용자 QA에서 시스템 알림 후 복구, 잠금·해제, Ctrl+Alt+Del / 작업 관리자 복귀, 미러링 화면의 직접 캡처가 정상 작동했으며 로컬 릴리스 빌드 완료를 확인했습니다. 다양한 Windows·드라이버·캡처 도구 환경, 반복·장시간 시험 및 배포 패키지 실행은 별도로 검증되지 않았습니다.

지원 소스 해상도는 QHD(2560×1440)이며 4K 지원은 후속 개발로 이관했습니다. 모든 모니터 재배치 및 타사 캡처 오버레이의 자동 복구를 보장하지 않습니다.

[한국어 README](README.ko.md) · [이전 출시노트](RELEASE_NOTES_v0.22.ko.md)
