/// Abstraction returning the current UTC timestamp for deterministic testing.
///
typedef ClockProvider = DateTime Function();

/// Default production clock returning `DateTime.now().toUtc()`.
DateTime defaultSystemClock() => DateTime.now().toUtc();
