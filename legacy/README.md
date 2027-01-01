# ApexPost Courier (legacy, Xamarin.Forms 5)

The old courier app that Week 10 migrates to .NET MAUI. One feature: **Today's deliveries**, a list page (ListView, pull to
refresh) and a details page (Mark as delivered, Share summary). The six deliveries come from `ApexPost.Courier/Data/deliveries.json`,
embedded in the assembly, so there is no API and no sign-in.

| Project | Format | Target |
|---|---|---|
| `ApexPost.Courier` | SDK-style | .NET Standard 2.0 (shared UI, view models, data) |
| `ApexPost.Courier.Android` | classic (non-SDK) | MonoAndroid 11 (Xamarin.Android) |

This folder is kept as the starting point and is **not built**: the Xamarin workloads are not installed for Visual Studio 2026 or the
.NET 10 SDK. The migrated app in `src/` must not reference `Xamarin.*` (see `MIGRATION-ASSESSMENT.md`).
