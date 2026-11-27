import 'package:flutter/material.dart';
import '../utils/app_error_handler.dart';

/// Floating notification card for user activities
/// (e.g. Registered successfully, Logged in, Password changed, Transfer sent)
class IjevoFloatCard {
  static void showSuccess(
    BuildContext context,
    String message, {
    String title = 'Success',
    Duration duration = const Duration(seconds: 4),
  }) {
    _show(
      context,
      title: title,
      message: message,
      icon: Icons.check_circle_rounded,
      iconColor: const Color(0xFF10B981), // Emerald
      iconBgColor: const Color(0xFF064E3B),
      duration: duration,
    );
  }

  /// Displays a friendly error card with an error code to the user,
  /// while reporting the technical stack trace / raw exception to Sentry.
  static void showError(
    BuildContext context,
    dynamic errorOrMessage, {
    String? title,
    String? code,
    StackTrace? stackTrace,
    Duration duration = const Duration(seconds: 5),
  }) {
    // 1. Sends to Sentry and gets friendly user text with code
    final parsed = AppErrorHandler.handle(errorOrMessage, stackTrace);

    final displayTitle = title ?? parsed.title;
    final displayCode = code ?? parsed.code;
    final displayMessage = displayCode.isNotEmpty && !parsed.message.contains(displayCode)
        ? '${parsed.message} [Error $displayCode]'
        : parsed.message;

    _show(
      context,
      title: displayTitle,
      message: displayMessage,
      icon: Icons.error_rounded,
      iconColor: const Color(0xFFEF4444), // Coral Red
      iconBgColor: const Color(0xFF7F1D1D),
      duration: duration,
    );
  }

  static void showInfo(
    BuildContext context,
    String message, {
    String title = 'Notice',
    Duration duration = const Duration(seconds: 4),
  }) {
    _show(
      context,
      title: title,
      message: message,
      icon: Icons.notifications_active_rounded,
      iconColor: const Color(0xFF38BDF8), // Sky Blue
      iconBgColor: const Color(0xFF0C4A6E),
      duration: duration,
    );
  }

  static void _show(
    BuildContext context, {
    required String title,
    required String message,
    required IconData icon,
    required Color iconColor,
    required Color iconBgColor,
    required Duration duration,
  }) {
    final messenger = ScaffoldMessenger.maybeOf(context);
    if (messenger == null) return;

    messenger.clearSnackBars();
    messenger.showSnackBar(
      SnackBar(
        behavior: SnackBarBehavior.floating,
        backgroundColor: Colors.transparent,
        elevation: 0,
        margin: const EdgeInsets.fromLTRB(16, 0, 16, 20),
        duration: duration,
        padding: EdgeInsets.zero,
        content: Container(
          padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 14),
          decoration: BoxDecoration(
            color: const Color(0xFF0E131F), // Modern deep card background
            borderRadius: BorderRadius.circular(16),
            border: Border.all(color: const Color(0xFF232B3E)),
            boxShadow: [
              BoxShadow(
                color: Colors.black.withValues(alpha: 0.35),
                blurRadius: 18,
                offset: const Offset(0, 8),
              ),
            ],
          ),
          child: Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Container(
                padding: const EdgeInsets.all(8),
                decoration: BoxDecoration(
                  color: iconBgColor,
                  shape: BoxShape.circle,
                ),
                child: Icon(icon, color: iconColor, size: 20),
              ),
              const SizedBox(width: 12),
              Expanded(
                child: Column(
                  mainAxisSize: MainAxisSize.min,
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      title,
                      style: const TextStyle(
                        color: Colors.white,
                        fontSize: 14,
                        fontWeight: FontWeight.bold,
                        letterSpacing: -0.2,
                      ),
                    ),
                    const SizedBox(height: 3),
                    Text(
                      message,
                      style: const TextStyle(
                        color: Color(0xFFCBD5E1),
                        fontSize: 13,
                        height: 1.35,
                      ),
                    ),
                  ],
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}
