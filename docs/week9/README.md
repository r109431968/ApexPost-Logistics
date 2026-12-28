# Week 9 screenshots and evidence

Android screenshots come from the emulator (Pixel 7, API 36) against the live API, unless marked **phone**. Most emulator
screenshots were captured from the emulator window with the Windows snipping tool, so they show the emulator frame; the
permission screenshots were taken inside the emulator with `adb shell screencap`. Phone screenshots come from a real Android
phone running the sample-data build (README, "Phone build with sample data"), with the phone's status bar.

## Use cases (Android)

| Use case | File | Theme | What it shows |
|---|---|---|---|
| UC1 | `uc1-create-offer.png` | dark | scanner with the camera preview, frame, torch, manual entry; "APX-99999999 is not in the system" with **Create shipment** |
| UC1 | `uc1-create-prefilled.png` | light | New shipment form opened from the scanner, tracking number filled in |
| UC1 | `uc1-found-details.png` | light | details page opened by the scanner (`../shipment-details`), back arrow present |
| UC1 / F | `feedback-success.png` | dark | scan feedback: green frame and ✓, "Found APX-10000001" |
| UC2 | `uc2-intake-light.png`, `uc2-intake-light-location.png` | light | camera photo (size and quality line), condition, notes; GPS coordinates, accuracy, fix time |
| UC2 | `uc2-intake-dark.png` | dark | the saved intake reloaded ("Saved earlier · 22 KB") |
| UC2 | `uc2-details-intake.png` | light | details page with the Counter intake card |
| UC3 / F | `uc3-scanner-bag.png` | light | scanner in bag mode: frame, status, "Bag 0 of 20" counter, torch, manual entry, Done |
| UC3 | `uc3-duplicate-rejected.png` | dark | red frame and ✕, "APX-10000001 is already in the bag", Bag 3 of 20 |
| UC3 | `uc3-bag-items.png` | dark | grouped list: In the bag (3), Rejected (duplicates and unknown), counter and fill bar |
| UC3 | `uc3-bag-summary.png` | dark | bag summary received as an object: parcels, weight, time, refusals, per city |
| UC3 / F | `uc3-bag-empty.png` | light | EmptyView of the grouped bag list |
| UC4 | `uc4-label-dark.png`, `uc4-label-light.png` | dark, light | label with QR code and Code 128 (white in both themes) |
| UC5 / F | `uc5-empty.png` | light | EmptyView before a file is chosen |
| UC5 | `uc5-preview.png` | light | grouped preview: Ready to import (8) / Will be skipped (6) with reasons |
| UC5 | `uc5-import-progress.png` | light | import in progress: "126 of 150 imported", progress bar, Cancel |
| UC5 | `uc5-result.png` | light | result: 7 created, 1 refused by the API, 6 skipped |
| UC5 | `uc5-result-409.png` | light | second import: every row refused with the API's 409 message |
| UC5 | `uc5-cancelled.png` | light | "Cancelled after 43 of 150" |
| UC6 | `uc6-nearest-dark.png`, `uc6-nearest-light.png` | dark, light | branches sorted by distance from Pune (280 m, 3.4 km…), details of the tapped branch |
| UC7 | `uc7-report.png` | dark | day report: summary and count by condition |
| UC7 | `uc7-saved.png` | dark | after Export CSV: "Saved: /storage/emulated/0/Download/apexpost-intake-2026-12-27.csv" |

## Permissions (Android)

| File | What it shows |
|---|---|
| `perm-camera-denied.png` | camera refused once: message and **Open settings** |
| `perm-camera-denied-permanently.png` | camera refused permanently: "Android will not ask again" and **Open settings** |
| `perm-location-denied.png` | location refused once (branch finder lists by name) |
| `perm-location-denied-permanently.png` | location refused permanently |

## Settings and themes

| File | What it shows |
|---|---|
| `settings-dark.png` | Dark selected |
| `settings-light.png` | Light selected |
| `settings-system.png` | System selected, following the device in dark mode ("now dark") |

## Windows fallbacks

| File | What it shows |
|---|---|
| `win-scanner-manual.png` | scanner on Windows: "not available on this device", manual entry |
| `win-intake-photo-file.png` | intake on Windows: **Choose a photo file** instead of the camera |
| `win-location.png` | location on Windows (network-based fix, about 8 km accuracy on the VM) |
| `win-csv-and-save.png` | CSV preview on Windows (FilePicker with the .csv filter) |
| `personal-label-on-laptop.png` | label page on Windows (the label scanned with the phone) |

## Personal evidence (phone)

| File | What it shows |
|---|---|
| `personal-own-label-scanned.jpg` | **phone**: the laptop's UC4 label scanned through UC1, details page, phone status bar |
| `personal-handwritten-parcel.jpg` | **phone**: intake of my handwritten note (name, date, "ApexPost Week 9"), photo and GPS location |
| `decisions-handwritten.jpg` | my signed, dated D1–D8 summary, photographed with the app's intake camera (UC2) and saved with **Save a copy of the photo** |
| `decisions-handwritten-intake.jpg` | **phone**: details page of APX-10000006 with that photo in the Counter intake card (28 Dec 2026, 22:53) |
| `week9-recording.mp4` | **phone**, 72 s: scan → details → intake (photo, GPS) → details → dispatch bag with 3 scans → summary |

The trainer's personal-code screenshot is not included: the trainer cancelled that item, so no code was issued.
The UC4 label page still has **QR code for any text** for scanner tests with values that are not tracking numbers.

## Measurements for DECISIONS.md

The app shows the numbers; DECISIONS.md is my own work.

| Decision | File | What it shows |
|---|---|---|
| D1 | `d1-decode-1.jpg` | **phone**, try 1: APX-10000001 QR on the laptop screen, added to the bag, "Decoded in" time |
| D1 | `d1-decode-2.jpg` | **phone**, try 2: same QR, refused as already in the bag, "Decoded in" time |
| D1 | `d1-decode-3.jpg` | **phone**, try 3: same QR, refused as already in the bag, "Decoded in" time |
| D2 | `d2-photo-full.jpg` | **phone**: notebook page photographed at full camera size, quality 60, with its file size |
| D2 | `d2-photo-1600.jpg` | **phone**: the same page at longest side up to 1600 px, quality 60, with its file size |
| D3 | `d3-indoor-medium-1.jpg` … `-3.jpg` | **phone**, indoors: three location fixes at Medium accuracy (accuracy, fix time, clock time) |
| D3 | `d3-indoor-high-1.jpg` … `-3.jpg` | **phone**, indoors: three location fixes at High accuracy |
| D3 | `d3-outdoor-medium-1.jpg` … `-3.jpg` | **phone**, outdoors: three location fixes at Medium accuracy |
| D3 | `d3-outdoor-high-1.jpg` … `-3.jpg` | **phone**, outdoors: three location fixes at High accuracy |
| D7 | `d7-bag-1-of-2.jpg` | **phone**, bag limit set to 2 in Settings: first parcel added, "Bag 1 of 2" |
| D7 | `d7-bag-full-scanner.jpg` | **phone**: second parcel added, "The bag is full (2). Tap Done and close the bag.", counter red |
| D7 | `d7-bag-full-list.jpg` | **phone**: dispatch bag page at 2 of 2, red counter and fill bar |

* D1: scanner "Decoded in … s" and "Last scan: … (format, camera)" (bag mode keeps the scanner open between scans).
* D2: intake photo line (size, pixel limit, quality) for different Settings → Intake photos values.
* D3: intake location line (accuracy, fix time, Medium/High, age of the position) indoors and near a window.
* D4: the permission screenshots. D5: the UC5 screenshots. D7: the UC3 screenshots and the bag limit. D8: the Windows screenshots.
