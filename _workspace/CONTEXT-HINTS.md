# CONTEXT HINTS â€” merge-tamth-standardize-branches (2026-12-07)
Task: Merge toÃ n bá»™ code cáº£i tiáº¿n tá»« origin/tamth vÃ o main, kiá»ƒm chá»©ng build/test vÃ  chuáº©n hÃ³a há»‡ thá»‘ng nhÃ¡nh Git Local & Remote (P1)
## Dá»¯ kiá»‡n Git & Pháº¡m vi tÃ¡c Ä‘á»™ng:
- Merge-base giá»¯a `main` (`3aecef8`) vÃ  `origin/tamth` (`b96a208`) lÃ  `38b3796`.
- `origin/tamth`: 17 commits (`504 files changed`) â€” thÃªm má»›i `ArmDrmAgent`, `WinAgent`, multi-client broadcast, multi-remote redesign, dual-pane file v2, Windows/Linux kiosk deploy, `SshClientFactory`, `TEST-CATALOG.md`...
- `main`: 9 commits tÃ i liá»‡u (`docs/architecture/01..04_*` & `docs/plans/PLAN-ecosystem-full-audit-roadmap-v4-2026-12-04/`).
- File xung Ä‘á»™t/trÃ¹ng duy nháº¥t giá»¯a 2 nhÃ¡nh: `.gitignore`.
- Há»‡ thá»‘ng nhÃ¡nh chuáº©n má»¥c tiÃªu: `main`, `staging`, `develop`, `feat/wayland` (Ä‘á»•i tá»« `wayland`).
- NhÃ¡nh cÅ© cáº§n gáº¯n tag `archive/*` rá»“i xÃ³a (Local + `origin`): `Lubuntu`, `feature/remote-improve-rustdesk`, `improve-v1-remaining`, `research/rustdesk-2026-09-29`, `feat/to-do-app`, `tamth`, `wayland`.
## Quy trÃ¬nh & Chá»‘t cháº·n báº¯t buá»™c:
- Workflow: `WF-DEVOPS + WF-REVIEW-STD` (Two-Eyes Principle: Senior Dev â†’ Tech Lead â†’ QA Engineer â†’ DevOps Engineer â†’ DevOps Lead).
- Chá»‘t cháº·n QA: `dotnet build --no-incremental` & `dotnet test` toÃ n Solution pháº£i PASS 100% trÆ°á»›c khi phÃ¢n nhÃ¡nh/push/xÃ³a nhÃ¡nh cÅ©.
- KhÃ´ng force-push lÃªn `main`; báº¯t buá»™c táº¡o tag `archive/<branch>` vÃ  push tag lÃªn `origin` trÆ°á»›c khi xÃ³a báº¥t ká»³ nhÃ¡nh cÅ© nÃ o.
## UNCERTAIN / Watch out:
- ThÆ° má»¥c `.gemini` hiá»‡n lÃ  Windows Junction bá»‹ Ä‘á»©t á»• Ä‘Ã­ch: PHáº¢I gá»¡ Junction báº±ng `cmd /c rmdir .gemini` rá»“i `git checkout -- .gemini` Ä‘á»ƒ khÃ´i phá»¥c `.gemini` tháº­t tá»« Git tree trÆ°á»›c khi merge.
- Khi há»£p nháº¥t `.gitignore`, pháº£i báº£o toÃ n cáº£ rule má»›i tá»« `origin/tamth` láº«n tÃ i liá»‡u trÃªn `main` (`docs/architecture/*`, `docs/plans/*`).
- Kiá»ƒm tra ká»¹ cáº¥u hÃ¬nh `.sln` vÃ  `TargetFramework` cá»§a cÃ¡c project má»›i (`ArmDrmAgent`, `WinAgent`) khi build & cháº¡y test sau merge.

