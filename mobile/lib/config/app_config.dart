class AppConfig {
  static const bool isProduction = bool.fromEnvironment('dart.vm.product');

  /// Override URL at compile-time using:
  /// flutter run --dart-define=API_URL=http://192.168.1.100:5261
  static const String _customApiUrl = String.fromEnvironment('API_URL', defaultValue: '');

  /// Resolves the base URL dynamically based on environment and platform
  static String get apiBaseUrl {
    if (_customApiUrl.isNotEmpty) {
      return _customApiUrl;
    }

    if (isProduction) {
      return 'https://api.ijevosend.com';
    }

    // Local Development
    // Uses localhost:5261 (mapped directly over USB via ADB reverse on Android, or native localhost on iOS/Web/Desktop)
    return 'http://localhost:5261';
  }

  static const String appName = 'Ijevo Send';
  static const String supportEmail = 'support@ijevosend.com';
}
