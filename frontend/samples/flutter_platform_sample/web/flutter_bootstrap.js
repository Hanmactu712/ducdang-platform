{{flutter_js}}
{{flutter_build_config}}

// Always load CanvasKit/Skwasm locally to satisfy the strict no-CDN CSP even when
// running `flutter run -d chrome` without `--no-web-resources-cdn`.
_flutter.buildConfig.useLocalCanvasKit = true;
_flutter.loader.load();
