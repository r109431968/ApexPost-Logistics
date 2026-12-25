# Week 9 screenshots and evidence

All screenshots go in this folder as `.png` (the handwritten summary as `.jpg`). Take them against the live API.
Android screenshots: phone (or emulator) with the status bar visible. Use the names below so WEEK9-DESIGN.md and the
reviewer can find them. "Theme" is a suggestion that covers both themes; take both if the trainer asks for every screen in both.

## Use cases (Android)

| # | File | Theme | What must be on it |
|---|---|---|---|
| 1 | `uc1-scanner-preview.png` | dark | scanner with the camera preview, frame, status text, torch button, manual entry |
| 2 | `uc1-found-details.png` | light | details page opened by scanning an existing shipment |
| 3 | `uc1-create-offer.png` | dark | "APX-… is not in the system" with **Create shipment** |
| 4 | `uc1-create-prefilled.png` | light | New shipment form with the scanned tracking number filled in |
| 5 | `uc2-intake-light.png` | light | intake page with photo, condition and location (coordinates, accuracy) |
| 6 | `uc2-intake-dark.png` | dark | the same page in dark |
| 7 | `uc2-details-intake.png` | light | details page with the "Counter intake" card |
| 8 | `uc3-bag-items.png` | dark | dispatch bag with several parcels and the counter |
| 9 | `uc3-duplicate-rejected.png` | dark | scanner in bag mode right after a duplicate: red frame / ✕ and the message |
| 10 | `uc3-bag-summary.png` | light | bag summary page |
| 11 | `uc4-label-light.png` | light | label with QR code and Code 128 |
| 12 | `uc4-label-dark.png` | dark | the same in dark (the label stays white) |
| 13 | `uc5-preview.png` | light | CSV preview: "Ready to import" and "Will be skipped" with reasons (`samples/shipments.csv`) |
| 14 | `uc5-importing.png` | dark | import in progress ("x of y imported", progress bar, Cancel) |
| 15 | `uc5-result.png` | light | result with the API's 409 on APX-10000001 |
| 16 | `uc6-branches-light.png` | light | branch list sorted by distance |
| 17 | `uc6-branches-dark.png` | dark | the same in dark, a branch tapped (details card) |
| 18 | `uc7-report.png` | light | day report summary (count by condition) |
| 19 | `uc7-saved.png` | dark | after Export CSV: the "Saved: …" line (and/or the file in the Files app) |

## Permissions (Android)

| # | File | What must be on it |
|---|---|---|
| 20 | `perm-camera-denied.png` | scanner after refusing the camera once: message + **Open settings** |
| 21 | `perm-camera-denied-permanently.png` | scanner after refusing twice ("Android will not ask again") + **Open settings** |
| 22 | `perm-location-denied.png` | intake or branch finder after refusing location once |
| 23 | `perm-location-denied-permanently.png` | the same after refusing permanently |

## Settings and themes

| # | File | What must be on it |
|---|---|---|
| 24 | `settings-system.png` | Settings with **System** selected |
| 25 | `settings-light.png` | Settings with **Light** selected |
| 26 | `settings-dark.png` | Settings with **Dark** selected |

## Windows fallbacks

| # | File | What must be on it |
|---|---|---|
| 27 | `win-scanner-manual.png` | scanner page on Windows: "not available on this device" + manual entry |
| 28 | `win-intake-photo-file.png` | intake on Windows with **Choose a photo file** (a photo chosen) |
| 29 | `win-location.png` | intake or branch finder on Windows: a fix, or the "location is off / not available" message |
| 30 | `win-csv-and-save.png` | CSV file dialog or day report Save As on Windows |

## Personal evidence (you only)

| # | File | What must be on it |
|---|---|---|
| 31 | `personal-own-label-scanned.png` | a UC4 label shown on your laptop (Windows app), scanned with your phone through UC1; phone status bar visible |
| 32 | `personal-handwritten-parcel.png` | intake page of your handwritten parcel label (your name, today's date, "ApexPost Week 9"): photo + your GPS location |
| 33 | `personal-trainer-code.png` | your trainer's personal code as a QR code, scanned with the camera (not typed): the "Last scan: … (QrCode, camera)" line. Do not commit the code anywhere else. |
| 34 | `decisions-handwritten.jpg` | your signed, dated D1–D8 summary photographed with the app's intake camera (then **Save a copy of the photo** on the details page) |
| 35 | recording, 60–90 s | scan → details → intake (photo and GPS) → back to details → dispatch bag with 3 scans → summary. Keep it small (under 50 MB) or upload it where the trainer asks and link it here. |

## Measurements for DECISIONS.md (screenshots you may want)

The app shows the numbers you need; DECISIONS.md is written by you.

* D1: the scanner's "Decoded in … s" and "Last scan: … (format, camera)" lines, a label on screen and on paper.
* D2: the intake's photo line (size in KB/MB, pixel limit, quality) at full size and at your chosen size (Settings → Intake photos).
* D3: the intake's location line (accuracy, "fix in … s", Medium/High) indoors and outdoors (Settings → Location).
* D4: screenshots 20–23.
* D5: screenshots 13–15 with `samples/shipments.csv` (and the "Stop at the first row" switch if you compare both).
* D7: screenshots 8–10 and the bag limit in Settings.
* D8: screenshots 27–30.
