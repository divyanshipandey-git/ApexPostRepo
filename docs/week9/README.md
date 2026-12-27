# Week 9 screenshots

Android app screenshots (emulator, Pixel 7 profile, API 36) for the Branch Operations Toolkit. File names start with the use case they show.

| Use case | Light | Dark |
|---|---|---|
| UC1 scanner, manual entry, not-found prompt, tracking number validation | `uc1-scanner-light`, `uc1-scanner-manual-light`, `uc1-notfound-light`, `uc1-create-prefilled-light`, `uc1-existing-result-light`, `uc1-scanner-label-light`, `uc1-scan-result-light`, `uc1-trackingnumber-invalid-light` | `uc1-scanner-manual-dark`, `uc1-notfound-dark`, `uc1-create-prefilled-dark`, `uc1-existing-result-dark` |
| UC2 parcel intake: empty, condition picker, photo, location, saved, details | `uc2-intake-empty-light`, `uc2-condition-picker-light`, `uc2-intake-photo-light`, `uc2-intake-location-light`, `uc2-intake-complete-light`, `uc2-details-intake-light` | `uc2-intake-dark`, `uc2-details-intake-dark` |
| UC3 dispatch bag: scanner, list, summary | `uc3-scanner-bag-light`, `uc3-bag-list-light`, `uc3-bag-summary-light` | `uc3-scanner-bag-dark`, `uc3-scanner-bag-dup-dark`, `uc3-bag-list-dark`, `uc3-bag-summary-dark` |
| UC4 label | `uc4-label-light` | `uc4-label-dark` |
| UC5 CSV import: start, preview, invalid rows, reasons, progress, result | `uc5-import-start-light`, `uc5-preview-top-light`, `uc5-preview-invalid-light`, `uc5-preview-reasons-light`, `uc5-import-progress-light`, `uc5-import-result-light` | `uc5-import-start-dark`, `uc5-preview-top-dark`, `uc5-preview-invalid-dark`, `uc5-import-result-dark` |
| UC6 nearest branch, and the list without distances when location is refused | `uc6-branch-finder-light`, `uc6-location-denied-fallback-light` | `uc6-branch-finder-dark` |
| UC7 day report: empty, filled, save dialog, saved | `uc7-report-empty-light`, `uc7-report-light`, `uc7-save-dialog-light`, `uc7-report-saved-light` | `uc7-report-dark` |

Windows (the same app run on Windows 11): `win-uc1-scanner-fallback`, `win-uc1-manual-entry`, `win-uc2-intake-photo-options`, `win-uc6-branch-finder`, `win-uc7-report-empty`. The scanner shows a message and a typed tracking number instead of the camera. The intake page keeps Take photo and Choose file, and the position comes from Windows location.

Permissions: `perm-camera-prompt-light`, `perm-camera-denied-once-light`, `perm-camera-denied-permanent-light`, `perm-location-prompt-light`, `perm-location-denied-once-light`, `perm-location-denied-permanent-light`.

Settings (theme, bag limit): `settings-light`, `settings-theme-options-light`, `settings-dark`.
