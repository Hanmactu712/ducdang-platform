import '../utils/clock_provider.dart';

/// Records deterministic startup performance milestones via [ClockProvider].
///
class StartupPerformanceTracker {
  /// Creates a [StartupPerformanceTracker].
  StartupPerformanceTracker({
    ClockProvider clock = defaultSystemClock,
  }) : _clock = clock;

  final ClockProvider _clock;
  final Map<String, DateTime> _marks = <String, DateTime>{};

  /// Immutable view of recorded milestone timestamps (UTC).
  Map<String, DateTime> get marks => Map<String, DateTime>.unmodifiable(_marks);

  /// Records a milestone timestamp under [label].
  DateTime mark(String label) {
    final now = _clock();
    _marks[label] = now;
    return now;
  }

  /// Returns elapsed duration between two recorded marks, or `null` if either is missing.
  Duration? elapsedBetween(String startLabel, String endLabel) {
    final start = _marks[startLabel];
    final end = _marks[endLabel];
    if (start == null || end == null) return null;
    return end.difference(start);
  }

  /// Clears all recorded milestones.
  void reset() => _marks.clear();
}
