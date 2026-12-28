# Design Decisions (Week 9)

## D1 – Barcode Library

**Options considered:** ZXing.Net.Maui and BarcodeScanning.Native.Maui with QRCoder.

**My decision:** I selected ZXing.Net.Maui because it handles both barcode scanning and barcode generation. Using one library also makes the implementation easier to manage instead of depending on two different libraries.

**Trade-off:** ZXing may not give the best results in every scanning condition, but using a single library keeps the code simpler and easier to maintain.

**What I would improve:** I would test more barcode types and compare the results under different lighting conditions.

**Measurements:**

| Attempt | ZXing, label on a poster in the emulator camera | ZXing, label on screen | BarcodeScanning.Native.Maui |
|---|---|---|---|
| 1 | 17 s | not tested | not tested |
| 2 | 19 s | not tested | not tested |
| 3 | 19 s | not tested | not tested |

How these were measured: in the Android emulator the camera shows a virtual room. I replaced the poster in that room with the label the app generated for APX-90000001 (QR code and barcode) and pointed the camera at it. Each time is from tapping Scan until the shipment lookup reached the API, taken from the API log, so it includes opening the scanner and starting the camera, not only the decoding. The emulator is slow, so these are not phone times. The app read the label every time and opened the shipment (docs/week9/uc1-scanner-label-light.png and docs/week9/uc1-scan-result-light.png). The screen case could not be tested in the emulator, and BarcodeScanning.Native.Maui is not installed in the project, so it was not compared.

Windows support: on Windows the scanner shows "Camera scanning is not available on this device. Type the tracking number below instead." and the manual entry box works. A manually typed APX-90000014 opened the shipment.

**Screenshot:** docs/week9/uc1-scanner-light.png, docs/week9/uc1-scanner-manual-light.png, docs/week9/uc1-scanner-label-light.png, docs/week9/uc1-scan-result-light.png

---

## D2 – Photo Quality vs Size

**Options considered:** Saving the original photo, resizing it without compression, or resizing and compressing it.

**My decision:** I kept the photo size at a maximum of 1280 pixels with JPEG quality set to 75. I chose this because the photo remains clear enough for normal use without taking up too much storage. Photos are stored in the application's private data folder and automatically deleted after 30 days.

**Trade-off:** The compressed photo loses some original quality, but the reduction in file size makes storage management easier.

**What I would improve:** I would test different image quality settings to see if the file size can be reduced further without affecting readability.

**Measurements:**

| Same photo | File size |
|---|---|
| Original photo (1440 x 1920 px) | 64,418 bytes (63 KB) |
| 1280 px, quality 75 (saved as 960 x 1280 px) | 13,482 bytes (13 KB) |

The photo was taken with the Android emulator camera, so it is a simple picture and the saving is smaller than a real phone photo would give. The saved file is about 21% of the original.

**Screenshot:** docs/week9/uc2-intake-photo-light.png

---

## D3 – GPS Accuracy vs Speed

**Options considered:** Medium accuracy, High accuracy, and using the last known location.

**My decision:** I kept Medium accuracy as the default because it is sufficient for normal location tracking and helps avoid unnecessary battery usage. High accuracy is also available in Settings when a more precise location is needed. I kept the GPS timeout at 15 seconds so the user does not have to wait too long if a location cannot be found.

The app currently waits for a fresh location fix rather than falling back to the last known location.

**Trade-off:** Medium accuracy may not always give the most precise result, but it is a reasonable choice for everyday usage.

**What I would improve:** I would test the GPS behaviour on more devices and in different environments to find the most suitable accuracy and timeout settings.

**Measurements:** I tested Medium and High accuracy on the Android emulator. Between tries I moved the emulator's test position (a spot in an open park for "outdoors", a spot inside a city building for "indoors"), the same way you would carry a device from place to place. The emulator has no real signal, so it reports the same accuracy everywhere; only the fix time changes. These are test positions, not my real location.

| Try | Outdoors, Medium | Outdoors, High | Indoors, Medium | Indoors, High |
|---|---|---|---|---|
| 1 | 4.7 s / 5 m | 7.8 s / 5 m | 5.4 s / 5 m | 4.4 s / 5 m |
| 2 | 7.1 s / 5 m | 4.6 s / 5 m | 5.7 s / 5 m | 5.8 s / 5 m |
| 3 | 5.2 s / 5 m | 6.5 s / 5 m | 6.3 s / 5 m | 5.1 s / 5 m |

*Each result is the fix time in seconds and the reported accuracy in metres, read from the intake page. Averages: outdoors Medium 5.7 s, outdoors High 6.3 s, indoors Medium 5.8 s, indoors High 5.1 s. The times differ by about a second and no pattern shows between Medium and High on the emulator, so on this test the accuracy level made no real difference to speed or accuracy.*

**Screenshots:** docs/week9/d3-medium-fix-light.png, docs/week9/d3-high-fix-light.png

On the Windows app the same button found a position in 0.1 s with a reported accuracy of about 7985 m (28.6520° N, 77.1680° E).

**Screenshot:** docs/week9/uc2-intake-location-light.png

---

## D4 – Permission Timing and Denial

**Options considered:** Requesting all permissions when the app starts or asking for them only when the user needs a particular feature.

**My decision:** I chose to request permissions only when they are needed. For example, camera permission is requested when the user opens a scanning or photo feature, while location permission is requested when capturing a location. If the user permanently denies a permission, the app provides an option to open device settings.

**Trade-off:** Users may see permission requests at different stages, but they know why the permission is needed instead of being asked for everything at startup.

**What I would improve:** I would add a short explanation before each permission request so users understand why the app needs access.

**Screenshots:**

- Permission refused once: docs/week9/perm-camera-denied-once-light.png (camera), docs/week9/perm-location-denied-once-light.png (location)
- Permission refused permanently: docs/week9/perm-camera-denied-permanent-light.png (camera), docs/week9/perm-location-denied-permanent-light.png (location)

---

## D5 – CSV Import Error Handling

**Options considered:** Stopping the complete import when an invalid row is found or continuing with the remaining valid rows.

**My decision:** I chose to continue importing valid rows even when some rows contain errors. This way, one incorrect record does not stop the entire import. Duplicate records and HTTP 409 conflicts are handled separately, with errors reported for the affected rows. I also added a limit of 200 rows and 512 KB per file to avoid processing unnecessarily large files.

**Trade-off:** Handling errors for individual rows requires additional logic, but it makes the import process more useful because valid records can still be imported.

**What I would improve:** I would add an option to download an error report showing the row number and the reason it was rejected.

**Result of importing `samples/shipments.csv`:** the file has 14 rows. The preview showed 9 ready and 5 not valid in the file (for example a bad tracking number, a weight that is not above 0 and a missing recipient). This import was run after the file had already been imported once, so the server rejected all 9 ready rows with 409 (tracking number already exists): 0 created, 9 rejected by the server, 0 skipped, 5 not valid in the file.

**Screenshot:** docs/week9/uc5-import-result-light.png

---

## D6 – Pass the Object or Pass an ID

**Options considered:** Passing the complete object between ViewModels or passing only its ID and loading the data again.

**My decision:** I used both approaches depending on the navigation requirement. The complete dispatch bag object is passed to the bag summary page because that page needs its information immediately. For other navigation, only the tracking number is passed and the required data is loaded again.

**Trade-off:** Loading data again can take an additional operation, but it avoids passing unnecessary data between screens and helps keep the information up to date.

**What I would improve:** I would review the remaining navigation flows to see whether any unnecessary data loading can be avoided.


**Screenshot:** docs/week9/uc3-bag-summary-light.png
---

## D7 – Dispatch Bag Rules

**Options considered:** Keeping a fixed bag limit or allowing users to configure it, and either accepting or rejecting unknown and duplicate tracking numbers.

**My decision:** I kept 12 as the default bag limit and made it configurable through Settings. Unknown tracking numbers and duplicate entries are rejected so that incorrect or repeated shipments are not added to the dispatch bag. When a duplicate is entered, the app informs the user that the tracking number is already present.

**Trade-off:** Users may need to correct a tracking number before adding it, but this helps maintain accurate dispatch records.

**What I would improve:** I would add a separate view where users can review the tracking numbers that were rejected.


**Screenshots:** docs/week9/uc3-scanner-bag-light.png, docs/week9/uc3-scanner-bag-dup-dark.png, docs/week9/uc3-bag-list-light.png
---

## D8 – Windows Fallback

**Options considered:** Disabling device-specific features on Windows or providing alternative ways to complete the same tasks.

**My decision:** I kept alternative options for features that may not be available on Windows:

- Camera: Users can enter the tracking number manually.
- Photo: Users can select an existing image through the file picker.
- GPS: Location is used only when the Windows device supports it.

This allows users to continue with the main workflow even when some device features are unavailable.

**What I saw when running the Windows app:** the scanner showed the manual entry message and opened a shipment from a typed number. "Choose file" opened the Windows file picker. "Take photo" opened the Windows Camera app, and this PC has no camera, so no photo could be taken. "Mark received here" recorded a position (about 7985 m accuracy). Saving a chosen photo on Windows was not completed.

**Trade-off:** The Windows experience is slightly different from mobile, but the main tasks can still be completed.

**What I would improve:** I would test these alternatives on different Windows devices and make unsupported-feature messages clearer.


**Screenshots:** docs/week9/win-uc1-scanner-fallback.png, docs/week9/win-uc1-manual-entry.png, docs/week9/win-uc2-intake-photo-options.png
---

## My Overall Summary

* D1 – Barcode Library: I selected ZXing.Net.Maui because it supports both barcode scanning and generation. I tested the generated label using my phone's scanner, and it was readable on screen. I preferred using one library, although I have not compared its internal decoding speed with the other library.
* D2 – Photo Quality: I kept the photo size at 1280 pixels with quality 75. The original photo was 64,418 bytes and the compressed photo was 13,482 bytes. I accepted some loss in image quality to save storage space.
* D3 – GPS: I selected Medium accuracy as the default and kept High accuracy as an option. In my emulator test, Medium accuracy took 8.0, 5.7 and 4.9 seconds with 5 metres of reported accuracy. I accepted slightly lower precision in exchange for a quicker position.
* D4 – Permissions: I requested camera and location permissions only when their features were used. I also tested permission denial and provided an option to open settings after permanent denial. This means users may see permission requests at different stages instead of all at once.
* D5 – CSV Import: I allowed valid rows to import even when some rows contained errors. My sample import processed 9 valid rows and 5 invalid rows. I accepted additional error-handling logic to avoid stopping the complete import because of a few incorrect records.
* D6 – Object or ID: I passed the complete dispatch bag object to the summary page and used only the tracking number for other navigation. This avoids passing unnecessary data, although reloading data requires an additional operation.
* D7 – Dispatch Bag Rules: I kept 12 as the default bag limit and made it configurable through Settings. Unknown and duplicate tracking numbers are rejected. This may require users to correct their entries, but it helps maintain accurate dispatch records.
* D8 – Windows Fallback: I provided manual tracking number entry instead of camera scanning, and Choose file next to Take photo, which opens the Windows Camera app. GPS is used only when supported by the device. The trade-off is that the Windows experience is different from mobile, but the main workflow remains available.
