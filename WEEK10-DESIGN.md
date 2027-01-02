# Week 10: offline counter, push alerts and migration (design)

Scope: the Branch app (`src/ApexPost.Branch`, Android and Windows) keeps working without a connection, shows Firebase push messages
and its own alerts, and keeps its secrets in SecureStorage. The API (`src/ApexPost.Api`) gets an intake endpoint, an idempotency
middleware and version checks. The Courier app (`src/ApexPost.Courier`) is the migrated Xamarin.Forms feature; its assessment is in
[MIGRATION-ASSESSMENT.md](MIGRATION-ASSESSMENT.md).

Data always reaches SQL Server through the API. Push messages are sent from the Firebase Console only; the API sends none.

## 1. Outbox to SQL Server

```mermaid
sequenceDiagram
    participant UI as Page / ViewModel
    participant Svc as OfflineShipmentDataService / IntakeStore
    participant CB as Couchbase Lite (shipments, intakes, outbox)
    participant Proc as OutboxProcessor
    participant API as ApexPost.Api
    participant SQL as SQL Server

    UI->>Svc: create shipment / change status / save intake
    Svc->>CB: one transaction: save the record + add an outbox entry (id = GUID, Pending)
    Svc->>Proc: Kick()
    Note over Proc: also runs on ConnectivityChanged, on app resume,<br/>from "Send now" and from the retry timer
    Proc->>CB: oldest Pending entry
    Proc->>API: POST / PATCH with Idempotency-Key = entry id, X-Device-Id, If-Match (status changes)
    API->>SQL: idempotency check, then the change (IdempotencyKeys row in the same request)
    API-->>Proc: 2xx (first answer is stored and replayed for the same key)
    Proc->>CB: delete the entry, post "N changes sent" notification
    alt network error, 5xx, 408, 429
        Proc->>CB: attempts + 1, last error, next try after 2, 4, 8 s ... up to 5 min
    else 400
        Proc->>CB: state Failed (reason kept), never retried
    else 409
        Proc->>CB: state Conflict (server version kept) and a notification
    else 401
        Proc->>Proc: pause until the user signs in again
    end
```

Rules the code follows (`Services/Sync/`):

* One run at a time (single-flight); entries go oldest first, one at a time.
* Retry wait is `2^attempts` seconds with a 5-minute cap (`RetryPolicy`); after 10 attempts the entry becomes Failed.
* `Idempotency-Key` is the outbox entry's id. The API stores the first response for a key in `IdempotencyKeys` and replays it
  (header `Idempotent-Replay: true`), so a request that was sent twice (the answer was lost) changes SQL Server once.
* A status change carries `If-Match` with the version the phone last saw; a mismatch is a 409 with the current version and status.
  The Outbox page offers **Keep server** (discard the local change) or **Send mine** (try again with the new version).
* The device id (a GUID in SecureStorage) is sent as `X-Device-Id` with every outbox request and stored with each intake.

Outbox and lists update through Couchbase change listeners (`ChangeSubscription`); a page disposes its subscription when it
disappears, so no listener outlives its page.

## 2. Firebase Console to the Notifications page

```mermaid
flowchart LR
    Console[Firebase Console<br/>Send message<br/>data: trackingNumber] --> FCM[Firebase Cloud Messaging]
    FCM -->|app closed or in background| Shade[Android notification shade]
    FCM -->|app open| Recv[PushService.OnMessageReceived]
    Shade -->|tap: MainActivity.OnNewIntent| Tap[PushService.OnMessageTappedAsync]
    Recv --> Notif[NotificationService.Post]
    Tap --> Notif
    Notif --> Store[(Couchbase: notifications, newest 50)]
    Notif -->|foreground| Banner[Banner at the top, hides after 4 s]
    Banner -->|tap| Open[NotificationOpener]
    Tap --> Open
    Store --> Page[Notifications page and unread badge]
    Open -->|has trackingNumber| Details[Shipment details route]
    Open -->|no trackingNumber| Page
    App[Outbox sent / failed / conflict,<br/>connection lost or back] --> Notif
```

* Two channels are created in `MainActivity.OnCreate` before any message can arrive: **Shipment updates** (high) and
  **Branch announcements** (default).
* The POST_NOTIFICATIONS permission (Android 13 and later) is asked when the user turns **Push alerts** on in Settings, not at launch.
  After a refusal the app explains why and offers to open the Android settings; the switch stays off.
* The token is read with `CheckIfValidAsync` then `GetTokenAsync`. Settings shows only the last 6 characters; the full token
  leaves the app only when the user presses **Copy token**. It is never logged.
* Topic: `branch-<city in lower case>` (for example `branch-derby`), with a switch in Settings to unsubscribe.
* A tap opens the shipment through the Shell route; if the app was closed, `NotificationOpener` keeps the request until the Shell
  exists (`ContinueWaitingAsync`), and `OnNewIntent` covers a tap while the app is running. A message without `trackingNumber`
  opens the Notifications page.
* Windows has no Firebase: `PushService` has a Windows partial that reports "not supported" and Settings says
  "Firebase messages are available on Android only". The Notifications page, banner and the app's own alerts still work there.

## 3. What is kept on the device (Couchbase)

| Collection | Content | Notes |
|---|---|---|
| `shipments` | masked copy of the shipments last loaded | index on tracking number and on status |
| `intakes` | intake records saved at the counter | also queued in the outbox |
| `outbox` | waiting changes: id, operation, payload, created time, attempts, last error, state | |
| `notifications` | the newest 50 messages | |
| `meta` | "last updated" times, the branch list | |

`ShipmentCacheRules` masks a shipment before it is stored: the name becomes "Jane E.", the phone keeps its last 4 digits, the
street address is dropped (the app shows "Address is not kept offline"), and the postal code, declared value and free-text
instructions are dropped. Only the fields needed for lists and details are kept. No token, password, FCM token or Firebase key
is ever written to Couchbase.

The database file is not encrypted (encryption is an Enterprise feature of Couchbase Lite); it relies on the Android app
sandbox, on `allowBackup="false"`, and on keeping the personal data out of it.

## 4. Secure storage (Part C)

* `TokenStorageService` is the only class that touches the token. It uses `SecureStorage` (Android Keystore backed). Tokens that an
  older build may have put in Preferences are moved once and deleted.
* If SecureStorage cannot be read (for example after a restore or a lock-screen change), all stored values are cleared and the
  user goes to the sign-in page.
* The device id is one GUID created on first use and kept in SecureStorage.
* **SC4, backup:** `android:allowBackup="false"` (plus `dataExtractionRules` and `fullBackupContent` that exclude everything).
  Android's cloud backup would otherwise copy the app's private files, including the Couchbase database and shared
  preferences, to the user's Google account and restore them to another phone, where the Keystore key that protects SecureStorage
  does not exist. Excluding the backup keeps personal data on the phone it was created on.

### OWASP Mobile Top 10 (2024)

| Risk | Where it applies | What the app does |
|---|---|---|
| M1 Improper credential usage | JWT, FCM token, Firebase `google-services.json` | JWT only in memory and SecureStorage; FCM token shown as the last 6 characters and never logged; `google-services.json` is git-ignored, only `google-services.sample.json` with placeholders is committed; no key in the source |
| M9 Insecure data storage | Couchbase cache, Preferences, backups | masked cache (see section 3), tokens not in Preferences, `allowBackup="false"` and extraction rules, the outbox holds business data only |
| M10 Insufficient cryptography | stored secrets, transport | the token is protected by the Android Keystore through SecureStorage; the app does no home-made encryption; cleartext HTTP is allowed only for the emulator alias 10.0.2.2 (`network_security_config.xml`); every other host must use HTTPS |

## 5. Service lifetimes

Branch app (`MauiProgram.cs`):

| Registration | Lifetime | Why |
|---|---|---|
| `CouchbaseDatabase`, the five repositories | singleton | one open database for the whole app |
| `ISecureStore`, `TokenStorageService`, `SessionState` | singleton | one session and one token store |
| `OutboxService`, `ConnectivityMonitor`, `NotificationService`, `NotificationOpener`, `PushService` | singleton | they own events and timers that must exist once |
| `OfflineShipmentDataService` (as `IShipmentDataService` and `IShipmentCache`), `ApiShipmentDataService`, `HttpOutboxTransport`, `ShipmentVersionStore` | singleton | share the version map and the HTTP client |
| `IntakeStore`, `BranchDirectory`, `ShipmentChangeNotifier` | singleton | hold state shared between pages |
| pages and view models | transient | each navigation gets fresh state; they dispose their change listeners when they disappear |

Courier app (`src/ApexPost.Courier/MauiProgram.cs`):

| Registration | Lifetime | Why |
|---|---|---|
| `IToastService`, `IDeviceInfoService`, `IFileShareService` | singleton | stateless wrappers over platform APIs |
| `DeliveryRepository` | singleton | remembers which deliveries are done; every page must see the same one |
| `DeliveriesViewModel`, `DeliveryDetailsViewModel`, both pages | transient | created by Shell when shown |
| `AppShell` | singleton | one window, one shell |

`MessagingCenter` is replaced by `WeakReferenceMessenger`. The list view model registers in `Start()` (page appears) and calls
`UnregisterAll(this)` in `Stop()` (page disappears), and the list reloads in `OnAppearing`, so a message missed in between is not lost.

### Partial classes or `#if`

The Courier's `DeviceInfoService` has one line that differs per platform. It is a `partial` method implemented in
`Platforms/Android` and `Platforms/Windows`, so the shared file has no `#if` blocks and each platform file only compiles for its
target. `MauiProgram` keeps two small `#if ANDROID` blocks in the Branch app for Firebase start-up, where a partial class would
need a whole extra type for one call.
