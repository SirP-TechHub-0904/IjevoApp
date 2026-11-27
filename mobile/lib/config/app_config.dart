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
      return 'https://secureijevo.ijevosend.com';
    }

    // Default to the live production API so developers and users run seamlessly
    // without requiring manual --dart-define flags or local backend setup.
    return 'https://secureijevo.ijevosend.com';
  }

  static const String appName = 'Ijevo Send';
  static const String supportEmail = 'support@ijevosend.com';
}
