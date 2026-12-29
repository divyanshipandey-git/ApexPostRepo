# Design Decisions (Week 9)

## D1 – Barcode Library

**Options considered:** ZXing.Net.Maui and BarcodeScanning.Native.Maui with QRCoder.

**My decision:** I selected ZXing.Net.Maui because it supports both barcode scanning and barcode generation. I decided to keep ZXing because using one library for both operations makes the implementation easier to manage. I did not test BarcodeScanning.Native.Maui because ZXing already covers both requirements and I did not find a strong enough reason to introduce another package.

In my emulator testing, the scanning attempts took 17, 19 and 19 seconds, including the time required to open the camera. I later tested scanning on my physical phone using barcode labels displayed on my laptop screen. The phone was able to scan all three labels successfully.

**Trade-off:** I did not get a separate performance comparison with the other library, but using one package keeps the implementation simpler.

**What I would improve:** I would compare both libraries with more barcode types and under different lighting conditions if I had more time. I would also test scanning from printed labels.

**Measurements:**

| Test | ZXing – emulator poster | ZXing – phone, laptop screen | ZXing – printed paper | BarcodeScanning.Native.Maui |
|---|---:|---:|---|---|
| Attempt 1 | 17 s | 2.4 s | Not tested | Not tested |
| Attempt 2 | 19 s | 1.5 s | Not tested | Not tested |
| Attempt 3 | 19 s | 5.2 s | Not tested | Not tested |
| **Average** | **18.3 s** | **3.0 s** | Not tested | Not tested |

*The phone scanning average was approximately 3 seconds, compared with approximately 18.3 seconds in the emulator. The phone timings were around six times faster in these tests.*

I also did one extra scan of `APX-20260102`, which took 1.4 seconds. I have kept this separate from the three main measurements.

**Additional observation:** I also tested scanning a PDF barcode label displayed on my laptop screen. When the label was flat and fully visible, the phone scanned it in about 1.3 to 1.4 seconds. When I tilted the label or part of it was cut off, scanning took longer, around 3.7 to 9 seconds. This showed that keeping the barcode flat and fully visible made scanning faster. These were screen scans, not printed paper tests.

**Evidence:** phone-scan-laptop-pdf-0101-try1-1.3s,phone-scan-laptop-pdf-0101-try2-7.0s, phone-scan-laptop-pdf-0102-try1-1.4s etc.. which are in docs/week9 folder.

**Windows support:** Camera scanning is replaced with manual tracking number entry on Windows.

**Measurement note:** The emulator timings include opening the camera and scanning the barcode. On the phone, the timer started when the camera became active and restarted after each successful read. This means the phone measurements include camera start-up for the first scan and the time from the previous read to the next scan.

**Screenshot:** `docs/week9/uc1-scanner-light.png`, `docs/week9/uc1-scanner-manual-light.png`, `docs/week9/uc1-scanner-label-light.png`, `docs/week9/uc1-scan-result-light.png`

**Phone evidence:** `docs/week9/phone-scan-0101-read.png`, `docs/week9/phone-scan-0102-read.png`, `docs/week9/phone-scan-0103-read.png`, `docs/week9/phone-scan-0102-flash-accepted.png`

---

## D2 – Photo Quality vs Size

**Options considered:** Saving the original photo, resizing it without compression, or resizing and compressing it.

**My decision:** I kept the photo size at a maximum of 1280 pixels with JPEG quality 75. In my emulator test, the original photo was 64,418 bytes, while the processed photo was 13,482 bytes. The compressed photo was approximately 21% of the original size. This was a good balance for keeping the photo usable without taking too much storage.

I also tested photo capture on my physical phone. The processed photo sizes were different depending on the photo. For example, the plain wall photo was 120 KB, while the photo on the Damaged form was 56 KB. The other saved photos were between 47 KB and 63 KB in my tests.

The phone screenshots show the processed photos, not the original files. Because of this, I cannot calculate the original-to-compressed size reduction for the phone photos.

Photos are stored in the application's private data folder and automatically deleted after 30 days.

**Trade-off:** Some image quality is lost, but the file size is reduced. The phone photos were larger than the emulator sample, probably because the phone camera captured more detail. The file size also changed depending on the scene.

**What I would improve:** I would test more photos with different resolutions and details, and compare both original and processed file sizes on the same physical device.

**Measurements:**

*Emulator test:*

| Same photo | File size |
|---|---:|
| Original photo | 64,418 bytes |
| 1280 px, quality 75 | 13,482 bytes |

*Physical phone test:*

| Photo | Processed file size |
|---|---:|
| Plain wall | 120 KB |
| Photo on the Damaged form | 56 KB |
| QR corner | 47 KB |
| GPS test photo | 60 KB |
| Another intake photo | 63 KB |

*The phone measurements are processed file sizes only. I did not capture the original file sizes for these photos.*

**Screenshot:** `docs/week9/uc2-intake-photo-light.png`

**Phone evidence:** `docs/week9/phone-intake-0101-photo.png`, `docs/week9/phone-intake-0102-damaged.png`, `docs/week9/phone-intake-0101-location.png`, `docs/week9/phone-gps-fix-1.png`, `docs/week9/phone-perm-location-denied-permanent-intake.png`

---

## D3 – GPS Accuracy vs Speed

**Options considered:** Medium accuracy, High accuracy, and using the last known location.

**My decision:** I selected Medium accuracy as the default and kept High accuracy available in Settings. In my emulator tests, Medium and High did not show a clear difference in location fix time. However, my physical phone tests showed a different result. Medium returned the location almost immediately, but the reported accuracy was around 100 m. High took a little longer but gave a more accurate location. I kept Medium as the default because it is faster and can be useful when an approximate location is enough. However, for recording the exact place where a parcel was received, High accuracy gives better results.

I also tested GPS on my physical phone. I checked the returned locations during these tests and found the locations accurate for the places I tested. The reported accuracy values were different between readings, so I have recorded the actual readings rather than assigning them to indoor/outdoor or Medium/High categories. I did not record which setting was used for each reading, so I cannot say which reading belongs to which condition.

I kept the timeout at 15 seconds. The slowest phone fix in these tests was 10.5 seconds, so the timeout still gave the app some extra time to obtain a location without making the user wait too long.

The app does not use the last known location. I chose this because an old location may not represent the user's current position, which could result in incorrect shipment or branch location details. Two phone readings returned in 0.2 seconds but had accuracy values of about 100 m. These values are much larger, which means those positions were less precise. They look like recent positions that Android returned immediately, rather than a new precise fix.

**Trade-off:** Medium accuracy is faster and may help save battery, but the location can be less precise. High accuracy takes a few more seconds but gives a more accurate location. For my phone tests, High was better when a more precise parcel location was needed. I did not measure battery consumption, so I cannot compare the actual battery usage of both settings.

**What I would improve:** I would test both accuracy settings on more devices and at different locations. I would also record the environment and selected accuracy setting for every test so that the results can be compared properly.

**Measurements – Android emulator:**

The following are emulator readings using simulated indoor and outdoor positions.

| Try | Outdoors, Medium | Outdoors, High | Indoors, Medium | Indoors, High |
|---|---|---|---|---|
| 1 | 4.7 s / 5 m | 7.8 s / 5 m | 5.4 s / 5 m | 4.4 s / 5 m |
| 2 | 7.1 s / 5 m | 4.6 s / 5 m | 5.7 s / 5 m | 5.8 s / 5 m |
| 3 | 5.2 s / 5 m | 6.5 s / 5 m | 6.3 s / 5 m | 5.1 s / 5 m |

*Each result is the fix time in seconds and the reported accuracy in metres, read from the intake page. The averages were 5.7 seconds for outdoors Medium, 6.3 seconds for outdoors High, 5.8 seconds for indoors Medium and 5.1 seconds for indoors High. The emulator results did not show a clear difference between Medium and High accuracy. However, the physical phone results showed a noticeable difference, with High giving better accuracy but taking longer to get a location.*

**Screenshots:** `docs/week9/d3-medium-fix-light.png`, `docs/week9/d3-high-fix-light.png`

**Measurements – Physical phone:**

| Reading | Fix time | Reported accuracy |
|---|---:|---:|
| 1 | 0.2 s | 100 m |
| 2 | 3.6 s | 20 m |
| 3 | 0.2 s | 102 m |
| 4 | 3.7 s | 15 m |
| 5 | 10.5 s | 23 m |
| 6 | 6.4 s | 16 m |

*The average time across all six readings was 4.1 seconds. The reported accuracy ranged from 15 m to 102 m. The two readings that returned in 0.2 seconds had larger accuracy values (about 100 m), which means they were less precise. They may have been recent positions returned by Android immediately. I have kept all six readings as recorded and have not assigned an environment or accuracy setting to individual rows because I did not record that information separately.*

**Additional phone tests – Medium and High accuracy:**

I performed another test on my physical phone using both Medium and High accuracy settings. All six readings were taken indoors near a window.

| Setting | Try | Fix time | Reported accuracy |
|---|---:|---:|---:|
| Medium | 1 | 0.2 s | About 100 m |
| Medium | 2 | 0.1 s | About 100 m |
| Medium | 3 | 0.1 s | About 100 m |
| High | 1 | 3.6 s | About 17 m |
| High | 2 | 2.5 s | About 17 m |
| High | 3 | 2.4 s | About 10 m |

**Average results:**

- Medium: About 0.1 seconds with around 100 m accuracy.
- High: About 2.8 seconds with around 15 m accuracy.

The results show that Medium was much faster, but High gave a more accurate location. High took about 2.7 seconds longer on average, but its reported accuracy was around six times better.

These results were different from my emulator tests, where Medium and High did not show a clear difference in fix time or reported accuracy. This shows that the results can vary between the emulator and a physical phone.

**Phone evidence:** `phone-gps-medium-1.png`, `phone-gps-medium-2.png`, `phone-gps-medium-3.png`, `phone-gps-high-1.png`, `phone-gps-high-2.png`, `phone-gps-high-3.png`

**Phone evidence:** `docs/week9/phone-gps-fix-1.png`, `docs/week9/phone-gps-fix-2.png`, `docs/week9/phone-gps-fix-3.png`, `docs/week9/phone-gps-fix-4.png`, `docs/week9/phone-gps-fix-5.png`, `docs/week9/phone-gps-fix-6.png`

On the Windows app the same button found a position in 0.1 s with a reported accuracy of about 7985 m (28.6520° N, 77.1680° E).

**Screenshot:** `docs/week9/uc2-intake-location-light.png`

---

## D4 – Permission Timing and Denial

**Options considered:** Requesting all permissions when the application starts or asking for them only when a feature needs them.

**My decision:** I decided to request permissions only when the user opens a feature that needs them. Camera permission is requested when opening the scanner or taking a photo. Location permission is requested when marking a shipment as received or using the branch finder.

On my physical phone, I tested both camera and location permission denial. When I denied permission once, the app showed the permission message and allowed me to try the feature again. I also tested the camera denial from the scanner screen. To capture the permission prompts again, I first went to the Android app settings and changed the permission to "Ask every time". After resetting it, the permission popup appeared again when I opened the feature.

I also tested permanent denial on my phone. In that case, Android did not show the normal permission popup again, and the app provided an Open Settings option. I checked the Android app permission settings to confirm the permission state.

**Trade-off:** Users may see permission requests at different stages, but they know why the application needs each permission. If permission is permanently denied, they can open Settings and allow it again.

**What I would improve:** I would add a short explanation before showing the Android permission popup so users understand why the app needs each permission.

**Screenshots:**

- Camera denied once on phone: `docs/week9/phone-perm-camera-denied-once.png`, `docs/week9/phone-perm-camera-denied-once-scanner.png`
- Location denied once on phone: `docs/week9/phone-perm-location-denied-once.png`
- Permission prompts after resetting to "Ask every time": `docs/week9/phone-perm-camera-prompt-after-reset.png`, `docs/week9/phone-perm-location-prompt-after-reset.png`
- Permission refused once – emulator: `docs/week9/perm-camera-denied-once-light.png` (camera), `docs/week9/perm-location-denied-once-light.png` (location)
- Permission refused permanently – existing screenshots: `docs/week9/perm-camera-denied-permanent-light.png` (camera), `docs/week9/perm-location-denied-permanent-light.png` (location)

**Physical phone evidence:**

- Camera permission prompt: `docs/week9/phone-perm-camera-prompt.png`
- Camera permanently denied: `docs/week9/phone-perm-camera-denied-permanent.png`
- Location permission when marking a shipment received: `docs/week9/phone-perm-location-prompt-intake.png`
- Location permission on Branch Finder: `docs/week9/phone-perm-location-prompt-branches.png`
- Location permanently denied: `docs/week9/phone-perm-location-denied-permanent-intake.png`, `docs/week9/phone-perm-location-denied-permanent-branches.png`
- Android app permission settings: `docs/week9/phone-perm-appinfo-none-granted.png`, `docs/week9/phone-perm-appinfo-camera-granted.png`

---

## D5 – CSV Import Error Handling

**Options considered:** Stopping the complete import when an invalid row is found or continuing with the remaining valid rows.

**My decision:** I chose to continue importing valid rows even when some rows contain errors. During my sample file test, 9 rows were valid and 5 were marked invalid. One of the invalid rows was a duplicate because row 12 repeated tracking number `APX-90000003`, which had already appeared earlier in the file.

All 9 valid rows returned HTTP 409 in my emulator/API test because the same file had already been imported before. This showed that duplicate records already present in the file and records already existing on the server are handled separately.

I also tested the sample file on my physical phone using the sample-data build, which uses in-memory data and does not call the API. In that run, 9 records were created and 5 were marked invalid. The invalid records showed the reason they could not be imported.

I also tested the same CSV file on Windows. The result was the same as on my phone, with 9 records ready to import and 5 records marked as unable to import. This gave me the same result on both devices.

Evidence: win-uc5-import-result which is inside docs/week9.

The invalid reasons included:

- `APX-1234`: Tracking number must be APX- followed by 8 digits.
- `APX-90000010`: Weight must be above 0.
- `APX-90000011`: Recipient name is missing.
- `APX-90000003`: Tracking number appears twice in the file.
- `APX-90000013`: Declared value must be a number.

I also kept a maximum limit of 200 rows and a file size limit of 512 KB.

**Trade-off:** Handling errors row by row requires additional logic, but it allows valid records to be processed without stopping the entire import. The phone sample-data result and the emulator/API result are from different runs, so their results are not directly the same.

**What I would improve:** I would add an option to download an error report showing the row number and reason for rejection.

**Results of importing `samples/shipments.csv`:**

| Test | Valid records | Invalid records | Result |
|---|---:|---:|---|
| Physical phone – sample-data build | 9 created | 5 not valid | 9 created, 0 rejected by server, 0 skipped |
| Emulator – API test | 9 valid | 5 invalid | All 9 valid rows returned HTTP 409 because the file had already been imported |

**Screenshot:** `docs/week9/uc5-import-result-light.png`

**Phone evidence:** `docs/week9/phone-import-preview-1.png`, `docs/week9/phone-import-invalid-reasons.png`, `docs/week9/phone-import-result-top.png`

---

## D6 – Pass the Object or Pass an ID

**Options considered:** Passing the complete object between ViewModels or passing only its ID and loading the data again.

**My decision:** I used both approaches depending on the requirement. I passed the complete dispatch bag object to the bag summary page because the bag exists only on the device and does not have an API ID that can be used to load it again from the server.

For other navigation, I passed only the tracking number and loaded the shipment details from the API. This helps ensure that the latest shipment information is displayed.

**Trade-off:** Passing the complete bag avoids needing to recreate it, while reloading shipment details requires an additional API call.

**What I would improve:** I would review the remaining navigation flows to see if any unnecessary data loading can be reduced.

**Screenshot:** `docs/week9/uc3-bag-summary-light.png`

---

## D7 – Dispatch Bag Rules

**Options considered:** Keeping a fixed bag limit or allowing users to configure it, and either accepting or rejecting unknown and duplicate tracking numbers.

**My decision:** I kept 12 as the default bag limit and made it configurable through Settings.

When the bag already contains 12 parcels, adding another parcel is rejected with the message "The bag is full (12 parcels)". I have a unit test named `The_bag_is_full_when_the_limit_is_reached` for this case.

Unknown tracking numbers are rejected with the message "No shipment with this number" instead of being added or just flagged.

If a tracking number is already in the bag, the app displays "Already scanned into this bag". It also gives colour and vibration feedback. On my physical phone, an accepted scan gave a short vibration with a green colour flash. A rejected scan gave a longer vibration with a red colour flash.

During my phone test, I added 3 parcels successfully. I also tested duplicate and unknown tracking numbers. The bag list showed 3 parcels in the bag and 5 rejected scans. The summary showed 3 parcels, a limit of 12, 4 duplicates and 1 unknown tracking number. The bag was open for 8 minutes and 17 seconds during this test.

**Trade-off:** Some entries may need to be checked again by the user, but the messages, colour changes and vibration feedback make it easier to identify accepted and rejected scans.

**What I would improve:** I would add a separate view to review rejected tracking numbers.

**Phone test results:**

| Test | Result |
|---|---|
| Default bag limit | 12 parcels |
| Accepted scans | 3 parcels added successfully |
| Duplicate scans | 4 rejected |
| Unknown tracking number | 1 rejected |
| Bag summary | 3 parcels, limit 12 |
| Bag open duration | 8 minutes 17 seconds |
| Accepted scan feedback | Green colour flash and short vibration |
| Rejected scan feedback | Red colour flash and longer vibration |

**Screenshots:** `docs/week9/uc3-scanner-bag-light.png`, `docs/week9/uc3-scanner-bag-dup-dark.png`, `docs/week9/uc3-bag-list-light.png`

**Phone evidence:** `docs/week9/phone-bag-0101-added.png`, `docs/week9/phone-bag-0102-added.png`, `docs/week9/phone-bag-0103-added.png`, `docs/week9/phone-bag-0101-duplicate.png`, `docs/week9/phone-bag-0102-duplicate.png`, `docs/week9/phone-bag-0103-duplicate.png`, `docs/week9/phone-bag-unknown-number.png`, `docs/week9/phone-bag-list.png`, `docs/week9/phone-bag-summary.png`, `docs/week9/phone-scan-0102-flash-accepted.png`, `docs/week9/phone-bag-flash-rejected.png`

---

## D8 – Windows Fallback

**Options considered:** Disabling device-specific features on Windows or providing other ways to complete the same tasks.

**My decision:** I kept other options for features that are not available on every Windows device:

- Camera: Users can enter the tracking number manually instead of scanning.
- Photo: Users can choose an existing image through the file picker.
- GPS: The app uses location when the Windows device supports it.
- File picker and file saver: I tested the CSV file picker on Windows and selected `shipments.csv`. The report export also uses a file dialog, but I did not capture that operation on Windows.
- Vibration: Windows does not provide the phone vibration feedback, so the colour flash is still used to show whether a scan was accepted or rejected.

**What I saw when running the Windows app:** The scanner showed the manual entry message, and I was able to open a shipment by entering its tracking number. When I selected "Choose file", the Windows file picker opened, and I selected `shipments.csv` for import. The import result showed 9 records ready and 5 that could not be imported. "Take photo" opened the Windows Camera app, but this PC does not have a camera, so I could not take a photo. "Mark received here" recorded a position with about 7985 m reported accuracy. The report export also uses a file dialog, but I did not capture it during my Windows testing. Vibration was not available on this PC, but the colour flash still showed whether a scan was accepted or rejected.

**Trade-off:** The Windows experience is a little different from mobile because some devices do not have a camera or vibration support. The file dialogs and manual entry still let users continue with the main tasks, and the colour flash gives scan feedback without vibration.

**What I would improve:** I would test the file picker and report saving on more Windows devices and make unsupported-feature messages clearer.

**Screenshots:** `docs/week9/win-uc1-scanner-fallback.png`, `docs/week9/win-uc1-manual-entry.png`, `docs/week9/win-uc2-intake-photo-options.png`, `docs/week9/win-uc5-csv-file-picker.png`, `docs/week9/win-uc5-import-result.png`

---

## My Overall Summary

* **D1 – Barcode Library:** I selected ZXing.Net.Maui because it supports both barcode scanning and generation. On my phone, the three main scans took 2.4, 1.5 and 5.2 seconds, with an average of 3 seconds. I also tested scanning a PDF label from my laptop screen. It was faster when the label was flat and fully visible, and took longer when it was tilted or partly cut off. I did not test printed labels or the other library.

* **D2 – Photo Quality:** I kept the photo size at 1280 pixels with quality 75. In the emulator test, the original photo was 64,418 bytes and the processed photo was 13,482 bytes. On my phone, processed photo sizes ranged from 47 KB to 120 KB. I could not calculate the phone compression ratio because I did not capture the original file sizes.

* **D3 – GPS:** I kept Medium accuracy as the default and High accuracy as an option. In my emulator tests, there was no clear difference between the two settings. However, on my physical phone, Medium returned a location in about 0.1 seconds with around 100 m accuracy, while High took about 2.8 seconds and gave around 15 m accuracy. High was slower but gave a much more precise location. I also kept my earlier six phone readings separately because I had not recorded which setting was used for each of them.

* **D4 – Permissions:** I requested camera and location permissions only when their features were used. I tested denied-once and permanent-denial cases on my phone. For the after-reset prompts, I first changed the permission setting to "Ask every time". When permission was permanently denied, the app showed an option to open Android Settings.

* **D5 – CSV Import:** I allowed valid rows to import even when some rows contained errors. On my phone, 9 records were created and 5 were marked invalid. I also tested the file on Windows, where 9 records were ready to import and 5 could not be imported. In the emulator/API test, all 9 valid rows returned HTTP 409 because the file had already been imported.

* **D6 – Object or ID:** I passed the complete dispatch bag object to the summary page and used only the tracking number for other navigation. This avoids passing unnecessary data, although reloading shipment details requires an additional API call.

* **D7 – Dispatch Bag Rules:** I kept 12 as the default bag limit and made it configurable through Settings. On my phone, 3 parcels were added successfully, while 4 duplicate scans and 1 unknown tracking number were rejected. Accepted scans gave green feedback with a short vibration, while rejected scans gave red feedback with a longer vibration.

* **D8 – Windows Fallback:** I provided manual tracking number entry instead of camera scanning and used the Windows file picker to select the CSV file for import. The import result showed 9 records ready and 5 that could not be imported. The report export also uses a file dialog, but I did not capture it on Windows. The Windows Camera app opened, but this PC did not have a camera. GPS worked with a reported accuracy of about 7985 m. Vibration was not available, but the colour flash still showed the scan result.