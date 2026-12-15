# docs/week6 - evidence

| Prefix | Content |
|---|---|
| `sonar/<run>/` | written by `scripts/sonar-scan.ps1`: quality gate, measures, issues, hotspots, summary.md |
| `sast/` | `dotnet list package --vulnerable --include-transitive` output per run |
| `a1-*.png`, `a1-0[1-3]-*.jpeg` | Sonar before (Activity history of the baseline analysis) and after, quality gate, issues, hotspots |
| `a2-*` | vulnerability demos from `week6-vuln-demo`: probe reports `a2-demo-<state>.md`, Burp/browser/Sonar screenshots |
| `a3-*.png`, `a3-security-smoke-<label>.md` | Burp: Proxy history, Repeater, Decoder (numbers match SECURITY-FINDINGS.md section 4); automatic re-test |
| `a4-*` | debugger sessions, Diagnostic Tools, dotnet-dump output (text only, never the dump) |
| `a5-*.png` | structured log, JSON log file, trace, metric |
| `b-*.png`, `b-playwright-run.txt` | admin panel screens (Playwright) and the step log |
