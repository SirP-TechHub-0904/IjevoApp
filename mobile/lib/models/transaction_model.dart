enum TransactionStatus { pending, delivered, succeeded, failed }

class TransactionModel {
  final String id;
  final String referenceNumber;
  final String recipientName;
  final String recipientInstitution;
  final String recipientAccount;
  final String countryCode;
  final double sendAmount;
  final String sendCurrency;
  final double payoutAmount;
  final String payoutCurrency;
  final double exchangeRate;
  final double fee;
  final DateTime createdAt;
  final TransactionStatus status;
  final String paymentMethod; // e.g. "Instant Bank Transfer", "Ijevo GBP Wallet"

  const TransactionModel({
    required this.id,
    required this.referenceNumber,
    required this.recipientName,
    required this.recipientInstitution,
    required this.recipientAccount,
    required this.countryCode,
    required this.sendAmount,
    required this.sendCurrency,
    required this.payoutAmount,
    required this.payoutCurrency,
    required this.exchangeRate,
    required this.fee,
    required this.createdAt,
    required this.status,
    required this.paymentMethod,
  });

  String get recipientInitials {
    final parts = recipientName.trim().split(' ');
    if (parts.length >= 2) {
      return '${parts[0][0]}${parts[1][0]}'.toUpperCase();
    }
    return recipientName.isNotEmpty ? recipientName[0].toUpperCase() : '??';
  }

  static List<TransactionModel> sampleTransactions = [];
}
