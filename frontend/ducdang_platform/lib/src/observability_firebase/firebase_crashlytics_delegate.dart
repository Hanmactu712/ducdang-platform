// Conditional export isolating mobile-only firebase_crashlytics for Web safety.
export 'firebase_crashlytics_delegate_stub.dart'
    if (dart.library.io) 'firebase_crashlytics_delegate_io.dart';
