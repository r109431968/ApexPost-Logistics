# VULN-DEMO.md - Week 6 (A2) vulnerability demonstrations

> **DO NOT MERGE THIS BRANCH.** `week6-vuln-demo` exists only to show that the SAST tools and the quality gate catch the
> vulnerability categories that have no real instance in ApexPost (SECURITY-FINDINGS.md SEC-06, SEC-07, SEC-09) plus SQL
> injection. Every vulnerable commit is followed by a fix commit. All data, keys and passwords on this branch are fictional and
> protect nothing; they are written into the code on purpose. Only the local apps on localhost are attacked.

## 1. The commits

| # | Category | Vulnerable commit | Fix commit | Expected detection | Evidence |
|---|---|---|---|---|---|
| D-1 | SQL injection (`FromSqlRaw` with the city pasted into the SQL) | `e55f61e` | `473204a` (`FromSql` = parameters) + `VulnDemoSqlInjectionTests` | **Build**: EF1002 is an error (warnings are errors). **SonarQube**: S2077 hotspot, external EF1002 issue. **Burp**: `city=' OR 1=1--` returns every tracking number, `WAITFOR DELAY` makes the answer 5 s late | `a2-demo-vulnerable.md`, `a2-sqli-burp-before.png`, `sonar/demo-2-vulnerable/` |
| D-2 | Stored XSS (`MarkupString` on the recipient name in the Admin panel) | `ffa8b80` | `c7990f4` | **Review**: `git grep "(MarkupString)"` (SonarQube Community has no taint analysis for Razor). **Browser/Burp**: an HTML name renders a real link; the inline script is blocked by the Admin CSP (defence in depth, visible in the console) | `a2-xss-before.png`, `a2-xss-after.png` |
| D-3 | Insecure storage (access token in `localStorage`) | `6272b4f` | `f66c770` | **Review**: `git grep "localStorage.setItem"`. **Browser**: DevTools > Application > Local Storage shows the raw JWT | `a2-storage-before.png`, `a2-storage-after.png` |
| D-4 | Hard-coded secrets (JWT signing secret, DB password) | `fc8ff06` | `04aa5a7` | **SonarQube**: S6418 and S2068 hotspots, quality gate fails (hotspots not reviewed). **Tests**: the Week 5 unit test for the random Development key fails. **Review**: `git grep "Password="` | `a2-demo-vulnerable.md`, `sonar/demo-2-vulnerable/hotspots.json` |

State commits: **clean** `5ecd0f9` (README + probe script only), **all four vulnerable** `fc8ff06`, **all fixed** = the tip of this branch.
After a fix the secret values are still in this branch's Git history: with real secrets, removing them from the code is not
enough - they must be **rotated** (new DB password, new signing key, which also ends every issued token).

## 2. Run it (lab VM, about 45 minutes, most of it waiting for scans)

SonarQube only sees lines as "new code" by `git blame` date, and these commits are older than the first scan. So the demo uses
its own SonarQube project (`ApexPost-VulnDemo`) and `-NoScm`: new code is then found by comparing with the previous analysis.
Three scans: clean (reference), vulnerable (gate must FAIL), fixed (gate must pass again).

```powershell
cd E:\ApexPost
git fetch
$env:SONAR_TOKEN = '<your squ_ user token>'

# --- 1. clean reference scan
git checkout 5ecd0f9
powershell -ExecutionPolicy Bypass -File .\scripts\sonar-scan.ps1 -ProjectKey ApexPost-VulnDemo -ProjectName ApexPost-VulnDemo -NoScm -Label demo-1-clean
#   SonarQube > Projects > ApexPost-VulnDemo > Project Settings:
#     Quality Gate = ApexPost Gate;  New Code = Previous version

# --- 2. vulnerable state
git checkout fc8ff06
powershell -ExecutionPolicy Bypass -File .\scripts\vuln-demo-probe.ps1 -Part static -Label vulnerable   # build FAILS (EF1002), unit test FAILS
dotnet build ApexPost.slnx -p:TreatWarningsAsErrors=false                                              # only to run the demo
powershell -ExecutionPolicy Bypass -File .\scripts\week6-run.ps1 -SkipBuild -NoWeb
powershell -ExecutionPolicy Bypass -File .\scripts\vuln-demo-probe.ps1 -Part live -Label vulnerable
#   screenshots: a2-sqli-burp-before.png (Burp Repeater: GET /api/v2/demo/tracking-numbers?city=%27%20OR%201%3D1--, admin token)
#                a2-xss-before.png      (the printed Admin address + F12 Console with the CSP message)
#                a2-storage-before.png  (F12 > Application > Local Storage > https://localhost:7341)
powershell -ExecutionPolicy Bypass -File .\scripts\week6-run.ps1 -Stop
powershell -ExecutionPolicy Bypass -File .\scripts\sonar-scan.ps1 -ProjectKey ApexPost-VulnDemo -ProjectName ApexPost-VulnDemo -NoScm -Label demo-2-vulnerable                        # gate must be ERROR
#   screenshots: a2-sonar-gate-failed.png, a2-sonar-hotspots.png (S2077, S2068, S6418), a2-sonar-issues.png (EF1002)

# --- 3. fixed state
git checkout week6-vuln-demo
powershell -ExecutionPolicy Bypass -File .\scripts\vuln-demo-probe.ps1 -Part static -Label fixed        # build OK, test OK, 0 hits
powershell -ExecutionPolicy Bypass -File .\scripts\week6-run.ps1 -NoWeb
powershell -ExecutionPolicy Bypass -File .\scripts\vuln-demo-probe.ps1 -Part live -Label fixed
#   screenshots: a2-sqli-burp-after.png, a2-xss-after.png, a2-storage-after.png
powershell -ExecutionPolicy Bypass -File .\scripts\week6-run.ps1 -Stop
powershell -ExecutionPolicy Bypass -File .\scripts\sonar-scan.ps1 -ProjectKey ApexPost-VulnDemo -ProjectName ApexPost-VulnDemo -NoScm -Label demo-3-fixed                              # gate OK again
#   screenshot: a2-sonar-gate-fixed.png

# --- 4. keep the evidence on the real branch (the files are untracked, so they move with you)
git checkout week6-security-admin
git add docs/week6
git commit -m "docs(week6): A2 vulnerability demo evidence (week6-vuln-demo, not merged)"
git pull --rebase
git push
```

## 3. Results

Filled from `docs/week6/a2-demo-vulnerable.md`, `a2-demo-fixed.md` and `docs/week6/sonar/demo-*/summary.md` (on
`week6-security-admin`, section 3 of SECURITY-FINDINGS.md).
