# Design Decisions (Week 9)

## D1 – Barcode Library

**Options considered:** ZXing.Net.Maui and BarcodeScanning.Native.Maui with QRCoder.

**My decision:** I selected ZXing.Net.Maui because it supports both barcode scanning and barcode generation. In my emulator testing, the scanning attempts took 17, 19 and 19 seconds, including the time required to open the camera. I decided to keep ZXing because using one library for both operations makes the implementation easier to manage. I did not test BarcodeScanning.Native.Maui because ZXing already covers both requirements and I did not find a strong enough reason to introduce another package.

**Trade-off:** I did not get a separate performance comparison with the other library, but using one package keeps the implementation simpler.

**What I would improve:** I would compare both libraries with more barcode types and under different lighting conditions if I had more time.

**Measurements:**

| Test | ZXing – emulator poster | ZXing – printed paper | BarcodeScanning.Native.Maui |
|---|---|---|---|
| Attempt 1 | 17 s | Not tested | Not tested |
| Attempt 2 | 19 s | Not tested | Not tested |
| Attempt 3 | 19 s | Not tested | Not tested |

*The ZXing timings include opening the camera and scanning in the emulator.*

**Additional observation:** I also checked the generated label using my phone's own scanner, and it was readable on the screen. I could not test a printed paper label because I was working in a VM without a printer or connected phone.

**Windows support:** Camera scanning is replaced with manual tracking number entry on Windows.

**Measurement note:** I measured the scanning time using a poster displayed in the Android emulator camera. Each measurement includes the camera start-up time and the time taken to scan the barcode.

**Screenshot:** docs/week9/uc1-scanner-light.png, docs/week9/uc1-scanner-manual-light.png, docs/week9/uc1-scanner-label-light.png, docs/week9/uc1-scan-result-light.png

---

## D2 – Photo Quality vs Size

**Options considered:** Saving the original photo, resizing it without compression, or resizing and compressing it.

**My decision:** I kept the photo size at a maximum of 1280 pixels with JPEG quality 75. In my test, the original photo was 64,418 bytes, while the processed photo was 13,482 bytes. The compressed photo was approximately 21% of the original size. This was a good balance for keeping the photo usable without taking too much storage.

Photos are stored in the application's private data folder and automatically deleted after 30 days.

**Trade-off:** Some image quality is lost, but the file size is reduced significantly.

**What I would improve:** I would test more photos with different resolutions and details because the sample photo used in the emulator was relatively simple. Real photos may give different compression results.

**Measurements:**

| Same photo | File size |
|---|---:|
| Original photo | 64,418 bytes |
| 1280 px, quality 75 | 13,482 bytes |

**Screenshot:** docs/week9/uc2-intake-photo-light.png

---

## D3 – GPS Accuracy vs Speed

**Options considered:** Medium accuracy, High accuracy, and using the last known location.

**My decision:** I selected Medium accuracy as the default and kept High accuracy available in Settings. In my emulator tests, the location fix times were mostly between 4 and 8 seconds. The outdoor Medium readings were 4.7, 7.1 and 5.2 seconds, giving an average of around 5.7 seconds. Medium and High did not show a clear difference in my tests.

I kept the timeout at 15 seconds because the slowest fix in my tests was 7.8 seconds. This gives some extra time to get a location without making the user wait too long.

The app does not use the last known location. I chose this because an old location may not represent the user's current position, which could result in incorrect shipment or branch location details.

**Trade-off:** A fresh location may take longer to obtain, but it avoids using an outdated location. The battery-saving benefit of Medium accuracy is the general reason for choosing it, but I did not measure battery consumption.

**What I would improve:** I would test GPS behaviour on more devices and in different environments to compare accuracy and response time.

**Measurements:** The following are emulator readings using simulated indoor and outdoor positions.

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

**Options considered:** Requesting all permissions when the application starts or asking for them only when a feature needs them.

**My decision:** I decided to request permissions only when the user opens a feature that needs them. Camera permission is requested when opening the scanner or taking a photo. Location permission is requested when marking a shipment as received or using the branch finder.

When a user refuses permission once, the app shows a message explaining that the feature cannot run and that permission will be requested again next time.

If the user permanently denies permission, the app explains that Android will not ask again and provides an Open Settings button.

**Trade-off:** Users may see permission requests at different stages, but they know why the application needs each permission.

**What I would improve:** I would add a short explanation before showing the Android permission popup.

**Screenshots:**
- Permission refused once: docs/week9/perm-camera-denied-once-light.png (camera), docs/week9/perm-location-denied-once-light.png (location)
- Permission refused permanently: docs/week9/perm-camera-denied-permanent-light.png (camera), docs/week9/perm-location-denied-permanent-light.png (location)

---

## D5 – CSV Import Error Handling

**Options considered:** Stopping the complete import when an invalid row is found or continuing with the remaining valid rows.

**My decision:** I chose to continue importing valid rows even when some rows contain errors. During my sample file test, 9 rows were valid and 5 were marked invalid. One of the invalid rows was a duplicate because row 12 repeated tracking number `APX-90000003`, which had already appeared earlier in the file.

All 9 valid rows returned HTTP 409 because the same file had already been imported before. This showed that the duplicate records already present in the file and the records already existing on the server are handled separately.

I also kept a maximum limit of 200 rows and a file size limit of 512 KB.

**Trade-off:** Handling errors row by row requires additional logic, but it allows valid records to be processed without stopping the entire import.

**What I would improve:** I would add an option to download an error report showing the row number and reason for rejection.

**Result of importing `samples/shipments.csv`:** 9 valid rows and 5 invalid rows. All 9 valid rows returned HTTP 409 because the file had already been imported.

**Screenshot:** docs/week9/uc5-import-result-light.png

---

## D6 – Pass the Object or Pass an ID

**Options considered:** Passing the complete object between ViewModels or passing only its ID and loading the data again.

**My decision:** I used both approaches depending on the requirement. I passed the complete dispatch bag object to the bag summary page because the bag exists only on the device and does not have an API ID that can be used to load it again from the server.

For other navigation, I passed only the tracking number and loaded the shipment details from the API. This helps ensure that the latest shipment information is displayed.

**Trade-off:** Passing the complete bag avoids needing to recreate it, while reloading shipment details requires an additional API call.

**What I would improve:** I would review the remaining navigation flows to see if any unnecessary data loading can be reduced.

**Screenshot:** docs/week9/uc3-bag-summary-light.png

---

## D7 – Dispatch Bag Rules

**Options considered:** Keeping a fixed bag limit or allowing users to configure it, and either accepting or rejecting unknown and duplicate tracking numbers.

**My decision:** I kept 12 as the default bag limit and made it configurable through Settings.

When the bag already contains 12 parcels, adding another parcel is rejected with the message "The bag is full (12 parcels)".

Unknown tracking numbers are rejected with the message "No shipment with this number" instead of being added or just flagged.

If a tracking number is already in the bag, the app displays "Already scanned into this bag". It also gives colour flash and vibration feedback so the user can easily notice the duplicate.

**Trade-off:** Some entries may need to be checked again by the user, but these rules help prevent incorrect and duplicate shipments.

**What I would improve:** I would add a separate view to review rejected tracking numbers.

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
* D3 – GPS: I selected Medium accuracy as the default and kept High accuracy as an option. In my emulator test, Medium accuracy took 4.7, 7.1 and 5.2 seconds with 5 metres of reported accuracy. I tested both Medium and High accuracy settings. Both showed the same 5 m accuracy, and I did not observe a clear difference in the time taken to get a location fix.
* D4 – Permissions: I requested camera and location permissions only when their features were used. I also tested permission denial and provided an option to open settings after permanent denial. This means users may see permission requests at different stages instead of all at once.
* D5 – CSV Import: I allowed valid rows to import even when some rows contained errors. My sample import processed 9 valid rows and 5 invalid rows. I accepted additional error-handling logic to avoid stopping the complete import because of a few incorrect records.
* D6 – Object or ID: I passed the complete dispatch bag object to the summary page and used only the tracking number for other navigation. This avoids passing unnecessary data, although reloading data requires an additional operation.
* D7 – Dispatch Bag Rules: I kept 12 as the default bag limit and made it configurable through Settings. Unknown and duplicate tracking numbers are rejected. This may require users to correct their entries, but it helps maintain accurate dispatch records.
* D8 – Windows Fallback: I provided manual tracking number entry instead of camera scanning, and Choose file next to Take photo, which opens the Windows Camera app. GPS is used only when supported by the device. The trade-off is that the Windows experience is different from mobile, but the main workflow remains available.
