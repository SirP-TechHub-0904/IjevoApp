import 'dart:async';
import 'dart:convert';
import 'dart:io';
import 'package:http/http.dart' as http;
import '../config/app_config.dart';
import 'storage_service.dart';

class ApiException implements Exception {
  final int statusCode;
  final String message;
  final String? errorCode;
  final dynamic details;

  ApiException({
    required this.statusCode,
    required this.message,
    this.errorCode,
    this.details,
  });

  @override
  String toString() => message;
}

class ApiService {
  static final http.Client _client = http.Client();

  static Map<String, String> _buildHeaders({bool requiresAuth = true}) {
    final headers = <String, String>{
      'Content-Type': 'application/json',
      'Accept': 'application/json',
    };

    if (requiresAuth) {
      final token = StorageService.authToken;
      if (token != null && token.isNotEmpty) {
        headers['Authorization'] = 'Bearer $token';
      }
    }

    return headers;
  }

  static Future<http.Response> _safeGet(Uri url, {Map<String, String>? headers}) async {
    try {
      return await _client.get(url, headers: headers).timeout(const Duration(seconds: 10));
    } on TimeoutException {
      throw ApiException(
        statusCode: 408,
        errorCode: '311',
        message: 'Connection timed out.',
      );
    } on SocketException {
      throw ApiException(
        statusCode: 503,
        errorCode: '310',
        message: 'Unable to connect.',
      );
    } catch (e) {
      if (e is ApiException) rethrow;
      throw ApiException(
        statusCode: 500,
        errorCode: '310',
        message: 'Unable to connect.',
      );
    }
  }

  static Future<http.Response> _safePost(Uri url, {Map<String, String>? headers, Object? body}) async {
    try {
      return await _client.post(url, headers: headers, body: body).timeout(const Duration(seconds: 10));
    } on TimeoutException {
      throw ApiException(
        statusCode: 408,
        errorCode: '311',
        message: 'Connection timed out.',
      );
    } on SocketException {
      throw ApiException(
        statusCode: 503,
        errorCode: '310',
        message: 'Unable to connect.',
      );
    } catch (e) {
      if (e is ApiException) rethrow;
      throw ApiException(
        statusCode: 500,
        errorCode: '310',
        message: 'Unable to connect.',
      );
    }
  }

  static dynamic _handleResponse(http.Response response) {
    dynamic body;
    try {
      body = jsonDecode(response.body);
    } catch (_) {
      body = response.body;
    }

    if (response.statusCode >= 200 && response.statusCode < 300) {
      return body;
    }

    String errorMessage = '';
    String? errorCode;

    if (body is Map<String, dynamic>) {
      // Check for ASP.NET Identity or ModelState validation errors: {"errors": {"Password": ["Too short"]}}
      if (body['errors'] is Map<String, dynamic>) {
        final errMap = body['errors'] as Map<String, dynamic>;
        for (final val in errMap.values) {
          if (val is List && val.isNotEmpty) {
            errorMessage = val.first.toString();
            break;
          }
        }
      }
      if (errorMessage.isEmpty) {
        errorMessage = body['message'] ?? body['error'] ?? body['title'] ?? '';
      }
      errorCode = body['code']?.toString() ?? body['errorCode']?.toString();
    } else if (body is String && body.isNotEmpty && !body.contains('<html') && !body.contains('Exception:')) {
      errorMessage = body;
    }

    // Default friendly messages by HTTP status code if backend didn't supply a clean message
    if (errorMessage.isEmpty || errorMessage.contains('Exception') || errorMessage.contains('at ')) {
      switch (response.statusCode) {
        case 400:
          errorMessage = 'Invalid details entered.';
          break;
        case 401:
          errorMessage = 'Incorrect email or password.';
          break;
        case 403:
          errorMessage = 'Access restricted.';
          break;
        case 404:
          errorMessage = 'Resource not found.';
          break;
        case 409:
          errorMessage = 'Account already exists.';
          break;
        case 423:
          errorMessage = 'Account temporarily locked.';
          break;
        case 429:
          errorMessage = 'Too many attempts. Please wait.';
          break;
        default:
          errorMessage = 'Service temporarily unavailable.';
      }
    }

    errorCode ??= response.statusCode.toString();

    throw ApiException(
      statusCode: response.statusCode,
      errorCode: errorCode,
      message: errorMessage,
      details: body,
    );
  }

  // -------------------------------------------------------------
  // AUTHENTICATION
  // -------------------------------------------------------------
  static Future<Map<String, dynamic>> login(String email, String password) async {
    final url = Uri.parse('${AppConfig.apiBaseUrl}/api/auth/login');
    final response = await _safePost(
      url,
      headers: _buildHeaders(requiresAuth: false),
      body: jsonEncode({
        'email': email.trim().toLowerCase(),
        'password': password,
      }),
    );

    final data = _handleResponse(response) as Map<String, dynamic>;
    if (data['accessToken'] != null) {
      await StorageService.setAuthToken(data['accessToken']);
      await StorageService.setRefreshToken(data['refreshToken']);
      await StorageService.setIsLoggedIn(true);
    }
    return data;
  }

  static Future<Map<String, dynamic>> register({
    required String email,
    required String password,
    required String firstName,
    required String lastName,
    required String phoneNumber,
    required String countryOfResidence,
    String? referralCode,
  }) async {
    final url = Uri.parse('${AppConfig.apiBaseUrl}/api/auth/register');
    final response = await _safePost(
      url,
      headers: _buildHeaders(requiresAuth: false),
      body: jsonEncode({
        'email': email.trim().toLowerCase(),
        'password': password,
        'firstName': firstName.trim(),
        'lastName': lastName.trim(),
        'phoneNumber': phoneNumber.trim(),
        'countryOfResidence': countryOfResidence,
        'referralCode': referralCode?.trim(),
      }),
    );

    return _handleResponse(response) as Map<String, dynamic>;
  }

  static Future<Map<String, dynamic>> verifyOtp({
    required String email,
    required String code,
    int purpose = 1, // 1 = EmailVerification
  }) async {
    final url = Uri.parse('${AppConfig.apiBaseUrl}/api/auth/verify-otp');
    final response = await _safePost(
      url,
      headers: _buildHeaders(requiresAuth: false),
      body: jsonEncode({
        'email': email.trim().toLowerCase(),
        'code': code.trim(),
        'purpose': purpose,
      }),
    );

    final data = _handleResponse(response) as Map<String, dynamic>;
    if (data['accessToken'] != null) {
      await StorageService.setAuthToken(data['accessToken']);
      await StorageService.setRefreshToken(data['refreshToken']);
      await StorageService.setIsLoggedIn(true);
    }
    return data;
  }

  static Future<Map<String, dynamic>> resendOtp({
    required String email,
    int purpose = 1,
  }) async {
    final url = Uri.parse('${AppConfig.apiBaseUrl}/api/auth/resend-otp');
    final response = await _safePost(
      url,
      headers: _buildHeaders(requiresAuth: false),
      body: jsonEncode({
        'email': email.trim().toLowerCase(),
        'purpose': purpose,
      }),
    );
    return _handleResponse(response) as Map<String, dynamic>;
  }

  static Future<Map<String, dynamic>> forgotPassword(String email) async {
    final url = Uri.parse('${AppConfig.apiBaseUrl}/api/auth/forgot-password');
    final response = await _safePost(
      url,
      headers: _buildHeaders(requiresAuth: false),
      body: jsonEncode({'email': email.trim().toLowerCase()}),
    );
    return _handleResponse(response) as Map<String, dynamic>;
  }

  static Future<Map<String, dynamic>> resetPassword({
    required String email,
    required String code,
    required String newPassword,
  }) async {
    final url = Uri.parse('${AppConfig.apiBaseUrl}/api/auth/reset-password');
    final response = await _safePost(
      url,
      headers: _buildHeaders(requiresAuth: false),
      body: jsonEncode({
        'email': email.trim().toLowerCase(),
        'code': code.trim(),
        'newPassword': newPassword,
      }),
    );
    return _handleResponse(response) as Map<String, dynamic>;
  }

  static Future<Map<String, dynamic>> changePassword({
    required String currentPassword,
    required String newPassword,
  }) async {
    final url = Uri.parse('${AppConfig.apiBaseUrl}/api/auth/change-password');
    final response = await _safePost(
      url,
      headers: _buildHeaders(requiresAuth: true),
      body: jsonEncode({
        'currentPassword': currentPassword,
        'newPassword': newPassword,
      }),
    );
    return _handleResponse(response) as Map<String, dynamic>;
  }

  static Future<void> logout() async {
    try {
      final url = Uri.parse('${AppConfig.apiBaseUrl}/api/auth/revoke-token');
      final rToken = StorageService.refreshToken;
      if (rToken != null) {
        await _safePost(
          url,
          headers: _buildHeaders(requiresAuth: true),
          body: jsonEncode({'refreshToken': rToken}),
        );
      }
    } catch (_) {}

    await StorageService.clearSession();
  }

  // -------------------------------------------------------------
  // USER PROFILE
  // -------------------------------------------------------------
  static Future<Map<String, dynamic>> getCurrentUser() async {
    final url = Uri.parse('${AppConfig.apiBaseUrl}/api/users/me');
    final response = await _safeGet(url, headers: _buildHeaders(requiresAuth: true));
    return _handleResponse(response) as Map<String, dynamic>;
  }

  // -------------------------------------------------------------
  // WALLETS & BALANCES
  // -------------------------------------------------------------
  static Future<List<dynamic>> getWallets() async {
    final url = Uri.parse('${AppConfig.apiBaseUrl}/api/wallets');
    final response = await _safeGet(url, headers: _buildHeaders(requiresAuth: true));
    return _handleResponse(response) as List<dynamic>;
  }

  static Future<Map<String, dynamic>> deposit({
    required String walletId,
    required double amount,
    required String paymentMethod,
    String? reference,
  }) async {
    final url = Uri.parse('${AppConfig.apiBaseUrl}/api/wallets/deposit');
    final response = await _safePost(
      url,
      headers: _buildHeaders(requiresAuth: true),
      body: jsonEncode({
        'walletId': walletId,
        'amount': amount,
        'paymentMethod': paymentMethod,
        'reference': reference,
      }),
    );
    return _handleResponse(response) as Map<String, dynamic>;
  }

  static Future<Map<String, dynamic>> convertCurrency({
    required String sourceCurrency,
    required String destinationCurrency,
    required double amount,
  }) async {
    final url = Uri.parse('${AppConfig.apiBaseUrl}/api/wallets/convert');
    final response = await _safePost(
      url,
      headers: _buildHeaders(requiresAuth: true),
      body: jsonEncode({
        'sourceCurrency': sourceCurrency,
        'destinationCurrency': destinationCurrency,
        'amount': amount,
      }),
    );
    return _handleResponse(response) as Map<String, dynamic>;
  }

  // -------------------------------------------------------------
  // PLAID BANK LINKING & OPEN BANKING
  // -------------------------------------------------------------
  static Future<Map<String, dynamic>> createPlaidLinkToken() async {
    final url = Uri.parse('${AppConfig.apiBaseUrl}/api/plaid/link-token');
    final response = await _safePost(
      url,
      headers: _buildHeaders(requiresAuth: true),
      body: jsonEncode({}),
    );
    return _handleResponse(response) as Map<String, dynamic>;
  }

  static Future<Map<String, dynamic>> exchangePlaidPublicToken({
    required String publicToken,
    required String institutionId,
    required String institutionName,
  }) async {
    final url = Uri.parse('${AppConfig.apiBaseUrl}/api/plaid/exchange-public-token');
    final response = await _safePost(
      url,
      headers: _buildHeaders(requiresAuth: true),
      body: jsonEncode({
        'publicToken': publicToken,
        'institutionId': institutionId,
        'institutionName': institutionName,
      }),
    );
    return _handleResponse(response) as Map<String, dynamic>;
  }

  static Future<List<dynamic>> getLinkedBankAccounts() async {
    final url = Uri.parse('${AppConfig.apiBaseUrl}/api/plaid/accounts');
    final response = await _safeGet(url, headers: _buildHeaders(requiresAuth: true));
    return _handleResponse(response) as List<dynamic>;
  }

  static Future<Map<String, dynamic>> getPlaidAccountBalance(String accountId) async {
    final url = Uri.parse('${AppConfig.apiBaseUrl}/api/plaid/accounts/$accountId/balance');
    final response = await _safeGet(url, headers: _buildHeaders(requiresAuth: true));
    return _handleResponse(response) as Map<String, dynamic>;
  }

  static Future<Map<String, dynamic>> verifyPlaidFunds(String accountId, double requiredAmount) async {
    final url = Uri.parse('${AppConfig.apiBaseUrl}/api/plaid/accounts/$accountId/verify-funds?requiredAmount=$requiredAmount');
    final response = await _safeGet(url, headers: _buildHeaders(requiresAuth: true));
    return _handleResponse(response) as Map<String, dynamic>;
  }

  // -------------------------------------------------------------
  // TRANSFERS & QUOTES
  // -------------------------------------------------------------
  static Future<Map<String, dynamic>> createQuote({
    required String sourceCurrency,
    required String destinationCurrency,
    required double sourceAmount,
  }) async {
    final url = Uri.parse('${AppConfig.apiBaseUrl}/api/quotes');
    final response = await _safePost(
      url,
      headers: _buildHeaders(requiresAuth: false),
      body: jsonEncode({
        'sourceCurrency': sourceCurrency,
        'destinationCurrency': destinationCurrency,
        'sourceAmount': sourceAmount,
      }),
    );
    return _handleResponse(response) as Map<String, dynamic>;
  }

  static Future<Map<String, dynamic>> createTransfer({
    required String quoteId,
    required String recipientId,
    required int paymentMethodType, // 1 = InAppWallet, 2 = Card, 3 = LinkedBankAccount
    String? transactionPin,
  }) async {
    final url = Uri.parse('${AppConfig.apiBaseUrl}/api/transfers');
    final response = await _safePost(
      url,
      headers: _buildHeaders(requiresAuth: true),
      body: jsonEncode({
        'quoteId': quoteId,
        'recipientId': recipientId,
        'paymentMethodType': paymentMethodType,
        'transactionPin': transactionPin,
      }),
    );
    return _handleResponse(response) as Map<String, dynamic>;
  }

  static Future<List<dynamic>> getTransfers() async {
    final url = Uri.parse('${AppConfig.apiBaseUrl}/api/transfers');
    final response = await _safeGet(url, headers: _buildHeaders(requiresAuth: true));
    return _handleResponse(response) as List<dynamic>;
  }

  // -------------------------------------------------------------
  // TRANSACTION PIN (SCA)
  // -------------------------------------------------------------
  static Future<Map<String, dynamic>> getPinStatus() async {
    final url = Uri.parse('${AppConfig.apiBaseUrl}/api/users/me/pin/status');
    final response = await _safeGet(url, headers: _buildHeaders(requiresAuth: true));
    return _handleResponse(response) as Map<String, dynamic>;
  }

  static Future<Map<String, dynamic>> verifyPin(String pin) async {
    final url = Uri.parse('${AppConfig.apiBaseUrl}/api/users/me/pin/verify');
    final response = await _safePost(
      url,
      headers: _buildHeaders(requiresAuth: true),
      body: jsonEncode({'pin': pin}),
    );
    return _handleResponse(response) as Map<String, dynamic>;
  }

  static Future<Map<String, dynamic>> setPin(String pin) async {
    final url = Uri.parse('${AppConfig.apiBaseUrl}/api/users/me/pin/set');
    final response = await _safePost(
      url,
      headers: _buildHeaders(requiresAuth: true),
      body: jsonEncode({'pin': pin}),
    );
    return _handleResponse(response) as Map<String, dynamic>;
  }

  // -------------------------------------------------------------
  // RECIPIENTS & SUPPORTED BANKS
  // -------------------------------------------------------------
  static Future<List<dynamic>> getRecipients() async {
    final url = Uri.parse('${AppConfig.apiBaseUrl}/api/recipients');
    final response = await _safeGet(url, headers: _buildHeaders(requiresAuth: true));
    return _handleResponse(response) as List<dynamic>;
  }

  static Future<List<dynamic>> getSupportedBanks(String countryCode) async {
    final url = Uri.parse('${AppConfig.apiBaseUrl}/api/recipients/banks?countryCode=$countryCode');
    final response = await _safeGet(url, headers: _buildHeaders(requiresAuth: false));
    return _handleResponse(response) as List<dynamic>;
  }
}
