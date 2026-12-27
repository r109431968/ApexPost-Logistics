\# D1 – Barcode Library



I selected \*\*ZXing.Net.Maui.Controls (version 0.10.4)\*\* for barcode scanning and generation. The other option was \*\*BarcodeScanning.Native.Maui with QRCoder\*\*, which uses separate packages. ZXing was already implemented and worked on my first scan, so I did not need to change it.



I tested QR code \*\*APX-10000001\*\* using an Android phone camera. The QR code was displayed on my laptop screen.



| Try | Label | Decoded in |

|---|---|---|

| 1 | Laptop screen | 2.20 s |

| 2 | Laptop screen | 2.51 s |

| 3 | Laptop screen | 7.23 s |



\*\*Screenshots:\*\* `docs/week9/d1-decode-1.jpg`, `d1-decode-2.jpg`, `d1-decode-3.jpg`



The exact reason for the longer time in the third try is unknown. Camera focusing or phone movement may have caused the delay.



I did not test printed labels because I did not have a printer. On Windows, camera scanning was not available in the app, so counter staff would need to enter tracking numbers manually.



The main trade-off is that Android supports camera scanning, while Windows requires manual entry. I did not test the alternative library, so I cannot compare their performance.



\*\*What I would improve:\*\* I would perform more scans under the same conditions to check the variation in scanning time.



\# D2 – Photo Storage and Retention



The app supports different photo sizes: full camera size, 2048, 1600, 1024 and 800 px. Photo quality can be set from 1 to 100, and the retention period can also be configured.



I tested both sizes at the same location with photo quality set to 60.



| Setting | Size |

|---|---:|

| Full camera size | 1.2 MB |

| Up to 1600 px | 177 KB |



\*\*Screenshots:\*\* `docs/week9/d2-photo-full.jpg`, `docs/week9/d2-photo-1600.jpg`



I selected \*\*1600 px, quality 60 and 30 days\*\* because the file is around 7 times smaller and the text is still clear. For 100 parcels per day, storage would be around 120 MB at full size compared to 18 MB at 1600 px.



Photos are stored only in the app's private folder on the phone. The API does not store them, and GPS information is removed from photos. Photos older than 30 days are deleted when the app opens. Unsaved photos are deleted immediately when retaken or removed.



The trade-off is that small print or slight damage may be less clear when zoomed in. Photos are also lost if the phone is lost or the app is uninstalled. A photo will not be available for complaints made after 30 days.



\*\*What I would improve:\*\* I would test quality 80 and compare it with quality 60.



\# D3 – GPS Accuracy



The app provides Medium and High accuracy options, a location timeout setting and an option to use the last known location.



I tested both accuracy settings at the same indoor and outdoor locations using my phone, with three attempts for each setting.



| Setting | Indoors | Outdoors |

|---|---|---|

| Medium (3 tries) | ±100 m · 0.0 s (all three) | ±13 / 12 / 13 m · 1.2 s |

| High (3 tries) | ±100 m · 0.0 s (all three) | ±14 / 12 / 12 m · 1.1–1.2 s |



\*\*Screenshots:\*\* `docs/week9/d3-indoor-medium-1.jpg` to `-3.jpg`, `d3-indoor-high-1.jpg` to `-3.jpg`, `d3-outdoor-medium-1.jpg` to `-3.jpg`, `d3-outdoor-high-1.jpg` to `-3.jpg`.



Indoors, the phone returned a location with ±100 m accuracy immediately, even with High accuracy selected. Outdoors, it got GPS accuracy of around ±12–14 m in about 1.2 seconds. I did not notice a clear difference between Medium and High on this phone. The main difference was between indoor and outdoor results.



I selected \*\*Medium accuracy, 10-second timeout and Last Known Location OFF\*\*. Medium gave similar results to High in my tests. The 10-second timeout gives enough time compared to the longest recorded fix of 1.2 seconds. Last Known Location is OFF because an old location may show the wrong place.



The trade-off is that indoor accuracy is only around ±100 m, so the exact counter location cannot be identified. With Last Known Location OFF, an intake may be saved without location if a new fix is not available within the timeout.



\*\*What I would improve:\*\* I would test GPS in a basement or another place with a weak signal to check the timeout behaviour.



\# D4 – App Permissions



The app has two permission options: ask for all permissions when the app starts or ask only when the user opens a feature that needs them.



The app asks for camera permission when the scanner page opens or when the user taps Take Photo. Location permission is requested when Mark Received Here or Nearest Branch is opened. No permissions are requested when the app starts.



| Case | Message | Button | Alternative |

|---|---|---|---|

| Permission denied once | You refused it this time. You can allow it in Settings. | Open Settings | Manual tracking entry or branch list by name |

| Permanently denied | Android will not ask again. Only Settings can enable it. | Open Settings | Same alternatives |



\*\*Screenshots:\*\* `docs/week9/perm-camera-denied.png`, `perm-camera-denied-permanently.png`, `perm-location-denied.png`, `perm-location-denied-permanently.png`



These four screenshots were taken on the emulator.



The app does not crash when permission is denied. I selected \*\*asking for permissions only when a feature needs them\*\* because users understand why permission is required when they tap Scan or use a location feature. It also avoids interrupting users when opening the app.



The trade-off is that the permission popup appears when the user first uses Scan or Take Photo. If permission is permanently denied, the user must open Settings manually.



\*\*What I would improve:\*\* I would add a short explanation screen before the Android permission popup to explain why the app needs access.



\# D5 – CSV Import



The app supports two import options: stop at the first invalid row or skip invalid rows and continue importing valid ones. Before importing, it shows a preview with "Ready to import" and "Will be skipped", including the reason for each skipped row.



Valid rows are sent to the API one by one, with a progress bar showing how many rows have been imported. Duplicate tracking numbers in the same file are treated as invalid. If the API returns 409 because a tracking number already exists, that row is refused and the remaining rows continue. The "Stop on first refusal" switch is OFF by default. The file limit is 1 MB and the import limit is 200 rows. When cancelled, the app stops before sending the next row and marks the remaining rows as not sent.



I tested `samples/shipments.csv` containing 14 rows using the emulator and the real API.



| Test | Result |

|---|---|

| First import | 8 ready, 6 skipped; 7 created, 1 refused (409) |

| Same file again | 8 valid rows returned 409; 6 invalid rows were still skipped |

| 150-row file, import running | 126 of 150 imported |

| 150-row file, Cancel pressed | Cancelled after 43 of 150 |



\*\*Screenshots:\*\* `docs/week9/uc5-preview.png`, `uc5-result.png`, `uc5-result-409.png`, `uc5-import-progress.png`, `uc5-cancelled.png`



I selected \*\*skip invalid rows and continue, with a maximum of 200 rows\*\*. This prevents one invalid row from stopping the other valid rows. The preview also shows all row errors before importing. The 200-row limit keeps the preview readable on a phone and avoids a very long import.



The trade-off is that some rows may be imported while others are skipped. Those skipped rows need to be corrected and imported again. Importing the same file again can return 409 for records that were already created.



\*\*What I would improve:\*\* I would add an option to download refused rows as a separate CSV so they can be corrected and imported again.



\# D6 – Passing Objects or IDs



The app uses two ways to pass data between pages: passing the complete object or passing only its ID.



| Page | What is passed | Reason |

|---|---|---|

| Details, Edit, Label, Intake | Tracking number (ID) | The data is stored in the API, so the page loads the latest data when opened. |

| Bag Summary | Complete DispatchBag object | The bag is stored only on the phone and does not have an API ID. |



\*\*Screenshots:\*\* `docs/week9/uc1-found-details.png`, `docs/week9/uc3-bag-summary.png`



After saving an intake, the new Counter Intake card appeared immediately on the Details page because the page loaded the data again.



I selected \*\*ID for API data and objects for local data\*\*. The trade-off is that opening a page using an ID requires an internet connection. The bag summary shows the data available when the bag was closed.



\*\*What I would improve:\*\* I would cache the last loaded shipment so its details could also be viewed without internet.



\# D7 – Dispatch Bag Rules



The app checks each scanned tracking number for its format, duplicates, bag capacity and API availability. Invalid formats, duplicates, full bags and unknown tracking numbers are rejected. Valid parcels are added with their city and weight.



Added parcels show a green frame with vibration. Rejected parcels show a red frame, longer vibration and a reason with time in the Rejected list. The counter turns amber at 80% and red when the bag is full.



| Test | Result |

|---|---|

| Bag limit set to 2 | 1 of 2, then 2 of 2; scanner stopped and showed the bag-full message. |

| Same QR scanned again | Red frame, duplicate message and Rejected count increased to 1. |



\*\*Screenshots:\*\* `docs/week9/d7-bag-1-of-2.jpg`, `d7-bag-full-scanner.jpg`, `d7-bag-full-list.jpg`, `d1-decode-2.jpg`, `uc3-bag-items.png`



I selected a default limit of \*\*20 parcels\*\*, stop scanning when the bag is full, reject unknown tracking numbers and show duplicates in red with a reason in the Rejected list. The limit can be changed from 1 to 200 in Settings. Unknown parcels are rejected because they must first be created in the system before they can be tracked.



I selected 20 as a reasonable starting limit. It can be increased or decreased from Settings depending on the number of parcels handled.



The trade-off is that staff must create unknown shipments before scanning them again. When the bag is full, they must close it and start a new one.



\*\*What I would improve:\*\* I would add an option to flag unknown parcels and allow them to be added with supervisor permission.



\# D8 – Windows Fallback



I checked how the app handles features on Windows compared with Android.



| Feature | Android | Windows |

|---|---|---|

| Scanner | Camera scanning | Camera unavailable; manual entry |

| Photo | Camera capture | Choose a photo file |

| GPS | Phone GPS | Windows location service; ±7985 m in VM |

| Files | CSV import and report save | CSV filter and Save As dialog |



\*\*Screenshots:\*\* `docs/week9/win-scanner-manual.png`, `win-intake-photo-file.png`, `win-location.png`, `win-csv-and-save.png`



Barcode labels containing QR and Code 128 are also generated on Windows. I displayed the label on the laptop and scanned it using my phone. Screenshot: `docs/week9/personal-label-on-laptop.png`.



I selected \*\*providing a working alternative for every feature instead of hiding unavailable features\*\*. This allows counter staff to continue working on Windows even without a camera or GPS.



The trade-off is that manual tracking-number entry is slower and can cause typing mistakes, although the APX plus 8-digit format check helps. Windows VM location accuracy was around ±8 km, which is not useful for identifying the exact receiving location.



\*\*What I would improve:\*\* I would test a USB barcode scanner on Windows because it works like a keyboard and can enter tracking numbers directly.

