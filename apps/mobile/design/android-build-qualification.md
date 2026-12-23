# Android native build qualification
Stacked on MOB-navigation d1851b9. Add INTERNET permission to main Android manifests, explicitly deny cleartext traffic, and bound per-app Gradle heap to 768 MiB, metaspace 384 MiB, workers 1, Kotlin in-process for this low-memory host. No signing or backend changes. Java 17, Android platform/build tools 36, NDK 28.2.13676358 and Flutter 3.44.0 available.
Before qualification the owner authorized disk cleanup excluding Nuqla. Free disk increased from 1.8 to 5.7 GiB by removing inspected temporary dependencies/build outputs and a clean, remotely verified WOW review worktree. No Nuqla paths, shared SDK/cache deletion, source changes, database deletion or test-evidence deletion.
Debug APK qualification only: `flutter build apk --debug --target-platform android-arm64 --no-pub` with compatible SDK environment. No test origin provided; a debug APK alone does not qualify authenticated live backend integration or production signing. iOS requires macOS/Xcode.

## Verified debug packaging (13 December 2026)
All three Android ARM64 debug APK builds completed successfully. APK signatures verified using Android build-tools 36.0.0 apksigner; aapt confirmed distinct application IDs, arm64-v8a and INTERNET permission. APKs remain on the VPS under each application's build/app/outputs/flutter-apk/app-debug.apk.
| Role | Application ID | Bytes | SHA-256 |
|---|---|---:|---|
| Candidate | com.alrabee.alrabee_candidate | 76885309 | 25832e3a44b08fed9a7df4fe571ad2793a57fd2b5120b2b9a12745933254d9b5 |
| Employer | com.alrabee.alrabee_employer | 76856293 | 3bb0c0b8cdc1868bdf03c2ec3493d865ab4c8299643eb7e8bafc6412707c3b35 |
| Admin | com.alrabee.alrabee_admin | 77010533 | 2879be320afc61a09a6881931270de372cafd1da3f07a992b5bd75d232500484 |
Only own generated intermediates removed after verification. Final free disk approximately 4.7 GiB. No APK binaries committed. Device installation/runtime, real backend, production signing and iOS are not yet qualified.
