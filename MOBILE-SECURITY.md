# Courier client security review (Week 6)

The courier client in this solution is the **offline courier app** `src/ApexPost.Courier.Console` (a .NET console app, the
desktop/emulator-style head) on top of `src/ApexPost.Courier.Offline` (Couchbase Lite store) and `src/ApexPost.Courier.Domain`.
There is no MAUI project in the repository; `ITokenStorage` is the seam where a MAUI `SecureStorage` implementation would be
registered, and the checklist below is written so it carries over to a mobile head.

## Checklist

| # | Area | State | Evidence / note |
|---|------|-------|-----------------|
| 1 | **Token storage** | Secure | `FileTokenStorage` encrypts the JWT with Windows DPAPI (`DataProtectionScope.CurrentUser` plus entropy). Existing test proves the file does not contain the token text (`FileTokenStorageCopilotTests`, proof 17/18 in `COPILOT-LOG.md`). A mobile head must use `SecureStorage` (Keychain / Keystore), never `Preferences` or a plain file. |
| 2 | **Token file location** | Residual risk | The default path is relative (`courier_token.json`, current directory). The content is encrypted and `*.json` is git-ignored, but a path under `%LOCALAPPDATA%\ApexPost\` would be better. Recommended change for release. |
| 3 | **Offline data at rest** | **Fixed in this branch** | Couchbase Lite Community cannot encrypt the database file. Scan `notes` and `location` (free text that can hold personal data, for example "leave with neighbour, gate code ...") are now AES-256-GCM encrypted per field (`AesGcmFieldProtector`). The key is random, stored only DPAPI-protected (`DpapiFieldKeyStore`), never in source or config. Routing fields (tracking number, courier id, sync status, time) stay clear so queries and sync work. Tests: `FieldProtectionTests` (ciphertext on disk, round trip, tamper, wrong key, legacy plaintext). |
| 4 | **Transport security** | Secure | Only `https://` base addresses (`appsettings.json`); no custom certificate validation callback and no "accept any certificate" code (`git grep ServerCertificateCustomValidationCallback` finds nothing). The Android emulator address `https://10.0.2.2:54402` needs the development certificate trusted on the emulator; do not "fix" that by disabling validation. |
| 5 | **Secrets in the client** | Secure | No API key, signing key or connection string in client code or `appsettings.json`. The partner API key is server-side only. |
| 6 | **Logging** | OK | Logs contain method and URI and the courier id, never the token, notes or signature (`AuthHeaderHandler` logs only "attached Bearer token"). Keep it that way; if the client adopts Serilog, reuse `ApexPost.Observability.SensitiveDataEnricher`. |
| 7 | **Authentication in the client** | Dev only | The login screen asks the user to type a courier id **and a role** and calls `/dev/token`. The server decides (ids must be in `DevTokens`, loopback only, Development only), so the client cannot escalate, but the role prompt must be removed and a real sign-in flow added before any release. |
| 8 | **Expiry and sync** | OK | Expired tokens are discarded on read; a 401 during sync clears the stored token and stops the batch. |
| 9 | **Input handling** | OK | `ShipmentScan.Create` rejects empty tracking number, courier id and location, and the API validates formats on upload; queries to the local store use bound parameters (`$trackingNumber`), never concatenation. |
| 10 | **Backups / device loss** | Note | DPAPI keys are bound to the Windows user. A stolen disk image without the user profile cannot read the token or the field key. On mobile, rely on the platform keystore and exclude the database from cloud backups. |

## Threats considered

| Threat | Mitigation |
|--------|------------|
| Someone copies the app data folder | Token and sensitive scan fields are encrypted; key is DPAPI-bound to the user. |
| Traffic interception on a shared network | TLS with normal certificate validation. |
| Tampering with a stored scan | GCM authentication fails on a changed `notes`/`location`; the document is logged and skipped, not trusted. |
| Token theft from logs or crash dumps | Tokens are never logged; do not commit dump files (see DEBUGGING-LOG.md). |

## Not covered

Root/jailbreak detection, certificate pinning and screen-capture protection apply to a MAUI build and are out of scope for the
console head; they are listed so the viva answer is complete.
