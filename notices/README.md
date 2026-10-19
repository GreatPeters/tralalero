# 게임 공지 작성 안내

[첫 공지 편집하기](https://github.com/GreatPeters/tralalero/edit/notice-publishing/notices/content/first-notice.md) · [배포 결과 확인](https://github.com/GreatPeters/tralalero/actions) · [게임이 읽는 공지 목록](https://greatpeters.github.io/tralalero/notices/feed.json)

## 첫 공지 올리기

1. 위의 **첫 공지 편집하기**를 열고 GitHub에 로그인합니다. 브랜치는 `notice-publishing`입니다.
2. `title_ko:` 뒤에 제목을 적고, `## ko` 바로 아래 빈 줄에 본문을 적습니다. `---`, 항목 이름, `## ko` 등 구분선은 유지합니다.
3. `publish: false`를 `publish: true`로 바꿉니다. 즉시 게시하려면 `date`, `starts`, `ends`는 비워 둡니다.
4. **Commit changes…**를 누르고 **Commit directly to the notice-publishing branch**를 선택하여 저장합니다.
5. 위의 **배포 결과 확인**에서 해당 커밋의 **Publish notices**가 초록색인지 확인합니다. 빨간색이면 게시되지 않았으며 직전의 정상 공지가 유지됩니다. 실패한 실행의 **Build validated feed**를 열면 잘못된 파일과 이유를 볼 수 있습니다.

게임은 실행/공지 창 열기 때 갱신하며, 성공한 목록은 15분 동안 재사용할 수 있습니다. 배포와 게임 갱신에 시간이 걸릴 수 있습니다. 앱에서 보이지 않으면 초록색 배포 완료와 `publish: true`, 시작/종료 시간을 먼저 확인합니다.

## 항목 의미

| 항목 | 입력 방법 |
| --- | --- |
| `publish` | `true`는 공개, `false`는 게임 목록에서 숨김 |
| `title_ko` / `## ko` 아래 | 한국어 제목·본문. 공개 시 둘 다 필수 |
| `title_en`, `title_ja`, `title_es` / 해당 구역 | 선택 번역. 언어별 제목·본문을 함께 입력. 비어 있으면 게임에서 한국어 표시 |
| `date` | 표시 날짜. 비우면 이 글을 마지막으로 저장한 시각 |
| `starts` | 게시 시작. 비우면 `date`와 같음 |
| `ends` | 게시 종료. 비우면 만료 없음 |
| `pinned` | `true`면 상단 고정, 기본 `false` |
| `link` | 현재 사용하지 않으므로 빈 칸 유지 |

날짜는 **한국 시간(KST), `YYYY-MM-DD HH:mm`** 형식입니다. `date ≤ starts < ends`여야 합니다. 예약 공지는 `date`와 `starts`를 원하는 같은 시각으로 적고, 종료가 필요할 때만 `ends`를 적습니다. 게임이 기기 시각으로 노출을 판단하므로 시작/종료 때 추가 배포는 필요 없습니다. 예약/숨김 초안도 **공개 저장소에서 읽을 수 있으므로 비밀 자료를 넣지 마세요.**

제목 120자, 본문 8,000자까지이며 일부 이모지는 2자로 계산됩니다. 줄바꿈을 사용할 수 있고 HTML/마크다운 서식은 게임에서 실행되지 않습니다. 본문에서 `## `로 시작하는 줄은 언어 구분용이므로 사용하지 마세요.

## 다음 공지·수정·취소

- 새 공지: [공지 폴더](https://github.com/GreatPeters/tralalero/tree/notice-publishing/notices/content)에서 **Add file → Create new file**을 선택합니다. `update-001.md`처럼 영문 소문자·숫자·`-`·`_`로 이름을 정하고, 기존 파일의 전체 양식을 복사한 후 제목·본문을 바꿉니다.
- 수정: 같은 파일을 편집하고 저장합니다. 읽음 표시 갱신에 필요한 버전은 Git 저장 이력에서 자동 증가합니다. 기존 글의 파일 이름은 바꾸지 마세요.
- 게시 취소: 해당 파일의 `publish`를 `false`로 바꾸어 저장합니다. 게임이 새 목록을 받아야 반영됩니다. 오류/오프라인이면 최근 정상 목록을 최대 7일 재사용할 수 있어 즉시 회수가 보장되지는 않습니다.
- 실수 복구: 파일의 **History**에서 이전 내용을 확인해 현재 파일에 다시 저장합니다. 이력을 강제 되돌리거나 force-push하지 마세요. 버전이 줄어들면 게임이 거부합니다.
- 최대 공개 공지 50개, 초안 파일 100개, 최종 피드 512 KiB입니다. 오래된 글은 숨기고 파일 이력은 유지할 수 있습니다.

## 운영 구조

`notice-publishing`은 게임 코드 브랜치와 독립된 공지 전용 브랜치입니다. 공지 원고·번역·날짜·수정 이력 및 필요한 검증/배포 코드만 보관합니다. 초기 원고는 비공개 상태의 빈 양식이고 실제 피드는 빈 목록입니다.

GitHub의 표준 Ubuntu Actions와 Pages만 사용합니다. 외부 서비스 계정·개인 토큰·결제 설정이 필요하지 않습니다. 빌드 작업은 `contents: read`, 배포 작업은 최신 커밋 확인용 `contents: read`, `pages: write`, `id-token: write`만 사용합니다. 게시 산출물은 `index.html`, `.nojekyll`, `notices/feed.json` 세 파일뿐입니다. 원고·검증 코드·테스트는 사이트 산출물에 포함하지 않습니다. 테스트 데이터는 실행 중 임시 폴더에서만 생성합니다.

로컬 검증은 Python 3.12와 Git으로 실행합니다. 변경은 먼저 커밋해야 하며 출력 폴더는 비어 있어야 합니다.

```sh
python -B -m unittest discover -s notices -p 'test_*.py' -v
python -B notices/publisher.py --output _notice_site
```

게시 브랜치에 게임 소스, 계정/세이브, 키, 내부 검토 보고서, 이미지 캡처를 넣지 마세요. 워크플로·검증기 수정은 운영 담당자에게 맡기고 일반 공지는 `notices/content/*.md`에서만 작성합니다.
