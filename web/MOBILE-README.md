# SkillSync mobile (Capacitor)

The Android/iOS apps are the same React web code wrapped with Capacitor
(2026-12-20) — one codebase for web and mobile.

## Run

```bash
cd web
npm install
npm run cap:sync      # build web + sync into android/ and ios/
npm run cap:android   # open Android Studio (needs Android SDK)
npm run cap:ios       # open Xcode (needs macOS)
```

Point the app at a reachable API before building for a device: create
`web/.env` with `VITE_API_BASE=https://your-api-host` (the API must allow
the app origin in `Cors:AllowedOrigins`; SignalR uses the same base).
For a local trial on the same network, use your machine's LAN address,
e.g. `VITE_API_BASE=http://192.168.1.10:5080` and add that origin to CORS.

## Identity

- App id: `app.skillsync.mobile`, name: SkillSync.
- Icon/splash sources: `resources/icon.png` (1024) and
  `resources/splash.png` (2732), pine `#0e2c24` with the brass swap mark;
  platform sizes already generated under `android/.../mipmap-*` and
  `ios/.../Assets.xcassets`.
- Status bar + splash hide are wired in `src/native.ts` (no-op on web).

## Limits

- Release signing, store listing and push notifications are not set up yet;
  in-app live notifications work over SignalR while the app is open.
- iOS builds require macOS/Xcode; Android builds require the Android SDK.
  Neither was compiled in the Linux build environment — the web bundle and
  `cap sync` are verified, native compilation is the next gate.
