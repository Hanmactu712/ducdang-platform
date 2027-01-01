# Flutter Platform Sample

Standalone multi-platform reference starter demonstrating all opt-in `apps/platform/*` packages with zero backend or cloud setup required by default.

## Quickstart (Sandbox Mode)

```powershell
cd frontend/samples/flutter_platform_sample
flutter pub get
flutter run -d chrome --no-web-resources-cdn
```

For production/release Web builds:

```powershell
flutter build web --release --no-web-resources-cdn
```

## Optional Live Mode

Pass `--dart-define=SAMPLE_USE_LIVE_FIREBASE=true` along with your self-hosted Firebase Web SDK path and public Firebase configuration.

## End-to-End Test

```powershell
# In terminal 1: chromedriver --port=4444
flutter drive --driver=test_driver/integration_test.dart --target=integration_test/sample_e2e_test.dart -d chrome
```
