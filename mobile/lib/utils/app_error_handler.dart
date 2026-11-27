import 'dart:async';
import 'dart:io';
import 'package:flutter/foundation.dart';
import 'package:sentry/sentry.dart';
import '../services/api_service.dart';

class AppErrorData {
  final String title;
  final String message;
  final String code;

  const AppErrorData({
    required this.title,
    required this.message,
    required this.code,
  });

  /// User-friendly message formatted with the support error code
  String get displayMessage => '$message [Error $code]';
}

class AppErrorHandler {
  /// Reports the raw technical error to Sentry for debugging,
  /// and returns a clean, human-friendly error with an error code for the user.
  static AppErrorData handle(dynamic error, [StackTrace? stackTrace]) {
    // 1. Log and capture to Sentry in background
    _reportToSentry(error, stackTrace);

    // 2. Parse into user-friendly message with clean code
    return parse(error);
  }

  static void _reportToSentry(dynamic error, [StackTrace? stackTrace]) {
    try {
      if (kDebugMode) {
        debugPrint('[CrashReporter] Capturing exception to Sentry: $error');
      }
      Sentry.captureException(error, stackTrace: stackTrace);
    } catch (_) {
      // Sentry reporting failure should never crash the app
    }
  }

  static AppErrorData parse(dynamic error) {
    if (error == null) {
      return const AppErrorData(
        title: 'Request Failed',
        message: 'An unexpected error occurred. Please try again.',
        code: '300',
      );
    }

    if (error is ApiException) {
      final code = error.errorCode ?? '${error.statusCode}';
      final title = _titleForStatus(error.statusCode, code);
      return AppErrorData(
        title: title,
        message: error.message,
        code: code,
      );
    }

    final rawStr = error.toString();

    // Network / Socket Connection Failures
    if (error is SocketException ||
        rawStr.contains('SocketException') ||
        rawStr.contains('Connection refused') ||
        rawStr.contains('Failed host lookup') ||
        rawStr.contains('Network is unreachable') ||
        rawStr.contains('OS Error') ||
        rawStr.contains('ClientException')) {
      return const AppErrorData(
        title: 'Network Issue',
        message: 'Unable to connect.',
        code: '310',
      );
    }

    // Network Timeouts
    if (error is TimeoutException ||
        rawStr.contains('TimeoutException') ||
        rawStr.contains('timed out')) {
      return const AppErrorData(
        title: 'Network Issue',
        message: 'Connection timed out.',
        code: '311',
      );
    }

    // Format / Parsing Exceptions
    if (error is FormatException || rawStr.contains('FormatException')) {
      return const AppErrorData(
        title: 'Network Issue',
        message: 'Unable to process response.',
        code: '312',
      );
    }

    // Clean up raw exception strings
    String cleanMsg = rawStr
        .replaceAll('Exception: ', '')
        .replaceAll('ApiException: ', '')
        .trim();

    if (cleanMsg.isEmpty || cleanMsg.contains('at ') || cleanMsg.contains('ClientException')) {
      cleanMsg = 'Something went wrong.';
    }

    return AppErrorData(
      title: 'Action Failed',
      message: cleanMsg,
      code: '300',
    );
  }

  static String _titleForStatus(int statusCode, String code) {
    if (code == '310' || code == '311' || code == '312') return 'Network Issue';

    switch (statusCode) {
      case 400:
        return 'Invalid Details';
      case 401:
        return 'Login Failed';
      case 403:
        return 'Access Denied';
      case 404:
        return 'Not Found';
      case 409:
        return 'Already Exists';
      case 423:
        return 'Account Locked';
      case 429:
        return 'Too Many Attempts';
      case 500:
      case 502:
      case 503:
      case 504:
        return 'Server Error';
      default:
        return 'Request Failed';
    }
  }
}
