import 'package:shared_preferences/shared_preferences.dart';

/// Abstraction over non-sensitive user preferences (theme, locale, flags).
///
abstract interface class PreferencesService {
  /// Reads a string preference by [key].
  Future<String?> getString(String key);

  /// Persists a string [value] under [key].
  Future<void> setString(String key, String value);

  /// Reads a boolean preference by [key].
  Future<bool?> getBool(String key);

  /// Persists a boolean [value] under [key].
  Future<void> setBool(String key, {required bool value});

  /// Deletes [key].
  Future<void> remove(String key);
}

/// Default [PreferencesService] backed by [SharedPreferences].
///
class SharedPreferencesService implements PreferencesService {
  /// Creates a [SharedPreferencesService].
  SharedPreferencesService([SharedPreferences? prefs]) : _prefs = prefs;

  SharedPreferences? _prefs;

  Future<SharedPreferences> _instance() async =>
      _prefs ??= await SharedPreferences.getInstance();

  @override
  Future<String?> getString(String key) async =>
      (await _instance()).getString(key);

  @override
  Future<void> setString(String key, String value) async {
    final prefs = await _instance();
    await prefs.setString(key, value);
  }

  @override
  Future<bool?> getBool(String key) async => (await _instance()).getBool(key);

  @override
  Future<void> setBool(String key, {required bool value}) async {
    final prefs = await _instance();
    await prefs.setBool(key, value);
  }

  @override
  Future<void> remove(String key) async {
    final prefs = await _instance();
    await prefs.remove(key);
  }
}
