# A3 security smoke test: after

Run by scripts/security-smoke.ps1 on 2026-12-14 14:42 against https://localhost:7241 and https://localhost:7141.
Code: week6-security-admin @ 5669fe5. Token lifetime: 15 min. Result: 15 PASS, 0 FAIL, the rest MANUAL/SKIPPED.
The same cases are tested by hand in Burp (SECURITY-FINDINGS.md section 4, screenshots a3-*.png).

| # | Check | Expected | Actual | Result |
|---|---|---|---|---|
| B-01 | no JWT | 401 + WWW-Authenticate: Bearer | HTTP 401, WWW-Authenticate: Bearer | PASS |
| B-02 | role Courier -> Admin in the payload, old signature | 401 invalid_token | payload changed: True; HTTP 401, Bearer error="invalid_token", error_description="The signature key was not found" | PASS |
| B-03 | alg:none, no signature | 401 | HTTP 401, Bearer error="invalid_token", error_description="The signature is invalid" | PASS |
| B-04 | expired token | 401 invalid_token, "The token expired" | tokens live 15 min here; test it in Burp with a token older than that, or start week6-run.ps1 -TokenMinutes 1 and run this again | MANUAL |
| B-05 | partner route without X-Api-Key | 401 | HTTP 401 | PASS |
| B-06 | partner route with a wrong key | 401 | HTTP 401 | PASS |
| B-07 | courier008 lists APX-10000004's scans (IDOR) | 200, 0 scans of courier-007 | HTTP 200, courier-007 scans visible to courier008: 0 (admin sees 5) | PASS |
| B-08 | courier007 uploads as courier-008 | 403 | HTTP 403 | PASS |
| B-09 | courier007 deletes / creates (admin only) | 403, 403 | DELETE HTTP 403, POST HTTP 403 | PASS |
| B-10 | city filter ' OR 1=1-- and WAITFOR DELAY 5 s | 200 with 0 items; answer in well under 5 s | HTTP 200, 0 items; WAITFOR request HTTP 200 in 0.02 s | PASS |
| B-11 | recipientName = x'); DROP TABLE Parcels;-- | 201 stored as text (or 400); table still there | create HTTP 201, stored name equal: True; list afterwards HTTP 200 | PASS |
| B-12 | recipientName = <script>alert(1)</script> (stored XSS) | stored as data; shown as text in the Admin panel | create HTTP 201; raw <script> in the JSON answer: True. Open https://localhost:7341/shipments/APX-53267755 and take a3-12 (the name must appear as text) | MANUAL |
| B-13 | tracking number = <script> in the URL | 404, payload not reflected | HTTP 404, Content-Type application/problem+json, raw <script> in the body: False | PASS |
| B-14 | API security headers | CSP default-src 'none', nosniff, DENY, no-store | CSP: 'default-src 'none'; frame-ancestors 'none'; base-uri 'none'; form-action 'none''; X-Content-Type-Options: 'nosniff'; X-Frame-Options: 'DENY'; Cache-Control: 'no-store' | PASS |
| B-15 | Web /Account/Login headers and cookies | CSP, nosniff, DENY; cookies Secure, HttpOnly, SameSite | HTTP 200; CSP set: True; nosniff: 'nosniff'; X-Frame-Options: 'DENY'; Set-Cookie: .ApexPost.Antiforgery=CfDJ8IsAXeZeyUJGjbYUpqUPsU9KjQySMpamvfi1yMS7ewXtqtrwKgGL7woal24Dt9pVy-r6-ZKxG9B7AwQ71uu9R-0dVpS_hCk979A3u1TCsJpo3JW2Ta9tC7UDPbtHaPuGadrSZpLlMNaYzUdh9V363V4; path=/; secure; samesite=strict; httponly / .ApexPost.TempData=; expires=Thu, 01 Jan 1970 00:00:00 GMT; path=/; secure; samesite=strict; httponly | PASS |
| B-16 | wrong sign-ins in a row | 401 ... then 429 | answers: 401,401,401,401,401,401,401,429; 429 at attempt 8 (this run already signed in 3 times); Retry-After: '' | PASS |
| B-17 | traceparent with a fixed trace id | X-Correlation-Id = 0af7651916cd43dd8448eb211c80319c | HTTP 200, X-Correlation-Id: '0af7651916cd43dd8448eb211c80319c' | PASS |
