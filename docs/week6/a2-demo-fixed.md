# A2 vulnerability demo: fixed

Commit: 38085c3 (chore(vuln-demo): probe survives a request that never reached the API). Written by scripts/vuln-demo-probe.ps1 on 2026-12-13 22:12.

## Static checks (no app running)

### Build (exit code 0): EF1002 lines

```text
Build succeeded.
    0 Warning(s)
    0 Error(s)
```

### Unit test In_Development_a_missing_signing_key_gives_a_random_key_for_this_run (exit code 0)

```text
Passed!  - Failed:     0, Passed:     2, Skipped:     0, Total:     2, Duration: 298 ms - ApexPost.UnitTests.dll (net10.0)
```

### git grep -n -F -e '(MarkupString)' -e 'localStorage.setItem' -e 'Password=' -e 'SigningSecret' -e 'FromSqlRaw($' (0 hits)

```text
(nothing)
```

## Live checks against https://localhost:7241 (2026-12-13 22:16)

### SQL injection: GET /api/v2/demo/tracking-numbers

```text
city = Northvale                              -> HTTP 200, 12 tracking numbers, 0.06 s
city = ' OR 1=1--                             -> HTTP 200, 0 tracking numbers, 0.04 s
city = x' OR 'a'='a                           -> HTTP 200, 0 tracking numbers, 0.03 s
city = x'; WAITFOR DELAY '0:0:5'--            -> HTTP 200, 0 tracking numbers, 0.02 s
```

### Stored XSS: shipment for the Admin panel

```text
POST /api/v2/shipments with recipientName = <a href="https://example.org/verify">Verify your account</a><img src=x onerror=alert(1)> -> HTTP 201
Open https://localhost:7341/shipments/APX-69673374 (signed in as admin) and press F12 > Console:
  vulnerable: the name is a real link 'Verify your account' and the console shows the CSP blocking the inline onerror script
  fixed:      the name is shown as text, exactly as typed
```

### Insecure storage: look in the browser

```text
Sign in at https://localhost:7341, then F12 > Application > Local Storage > https://localhost:7341
  vulnerable: key apexpost.accessToken holds the raw JWT (decode the middle part in Burp Decoder, never on a website)
  fixed:      no apexpost.accessToken; Session Storage only holds an encrypted, unreadable value
```

