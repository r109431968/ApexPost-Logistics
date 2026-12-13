# A2 vulnerability demo: vulnerable

Commit: fc8ff06 (demo(secrets): VULNERABLE - JWT signing secret and a database password in the code). Written by scripts/vuln-demo-probe.ps1 on 2026-12-13 21:10.

## Static checks (no app running)

### Build (exit code 1): EF1002 lines

```text
E:\ApexPost\ApexPost.Infrastructure\VulnDemo\CitySearch.cs(16,14): error EF1002: Method 'FromSqlRaw' inserts interpolated strings directly into the SQL, without any protection against SQL injection. Consider using 'FromSql' instead, which protects against SQL injection, or make sure that the value is sanitized and suppress the warning.
Build FAILED.
    0 Warning(s)
    1 Error(s)
```

### Unit test In_Development_a_missing_signing_key_gives_a_random_key_for_this_run (exit code 1)

```text
  Failed ApexPost.UnitTests.Api.ApiSecurityTests.In_Development_a_missing_signing_key_gives_a_random_key_for_this_run [265 ms]
   Assert.True() Failure
Failed!  - Failed:     1, Passed:     1, Skipped:     0, Total:     2, Duration: 308 ms - ApexPost.UnitTests.dll (net10.0)
```

### git grep -n -F -e '(MarkupString)' -e 'localStorage.setItem' -e 'Password=' -e 'SigningSecret' -e 'FromSqlRaw($' (6 hits)

```text
ApexPost.Admin/Components/Pages/Login.razor:91:            await JS.InvokeVoidAsync("localStorage.setItem", "apexpost.accessToken", token.AccessToken);
ApexPost.Admin/Components/Pages/Shipments/ShipmentDetails.razor:63:                        <dt class="col-sm-4">Name</dt><dd class="col-sm-8">@((MarkupString)(_shipment.Recipient?.Name ?? ""))</dd>
ApexPost.Api/Security/JwtSettings.cs:17:    private const string DevelopmentSigningSecret = "kQ7wZp2vN9xR4tL8mB3cF6hJ1yD5sG0aEuT3nW8qX2rV6bM9";
ApexPost.Api/Security/JwtSettings.cs:54:            return new JwtSettings(issuer, audience, TimeSpan.FromMinutes(minutes), Encoding.UTF8.GetBytes(DevelopmentSigningSecret), keyIsEphemeral: false);
ApexPost.Infrastructure/VulnDemo/CitySearch.cs:16:            .FromSqlRaw($"SELECT * FROM Parcels WHERE RecipientCity = '{city}'")
ApexPost.Infrastructure/VulnDemo/ReportingDefaults.cs:11:        "Server=(localdb)\\MSSQLLocalDB;Database=ApexPostReports;User Id=apexpost_reports;Password=Rep0rts!Demo2026;TrustServerCertificate=True";
```

## Live checks against https://localhost:7241 (2026-12-13 21:13)

### SQL injection: GET /api/v2/demo/tracking-numbers

```text
city = Northvale                              -> HTTP 200, 11 tracking numbers, 0.07 s
city = ' OR 1=1--                             -> HTTP 200, 34 tracking numbers, 0.04 s
city = x' OR 'a'='a                           -> HTTP 200, 34 tracking numbers, 0.03 s
city = x'; WAITFOR DELAY '0:0:5'--            -> HTTP 200, 0 tracking numbers, 5.05 s
```

### Stored XSS: shipment for the Admin panel

```text
POST /api/v2/shipments with recipientName = <a href="https://example.org/verify">Verify your account</a><img src=x onerror=alert(1)> -> HTTP 201
Open https://localhost:7341/shipments/APX-65700600 (signed in as admin) and press F12 > Console:
  vulnerable: the name is a real link 'Verify your account' and the console shows the CSP blocking the inline onerror script
  fixed:      the name is shown as text, exactly as typed
```

### Insecure storage: look in the browser

```text
Sign in at https://localhost:7341, then F12 > Application > Local Storage > https://localhost:7341
  vulnerable: key apexpost.accessToken holds the raw JWT (decode the middle part in Burp Decoder, never on a website)
  fixed:      no apexpost.accessToken; Session Storage only holds an encrypted, unreadable value
```

