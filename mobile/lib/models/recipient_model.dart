enum RecipientType { bankAccount, mobileMoney }

class RecipientModel {
  final String id;
  final String fullName;
  final String countryCode;
  final String currencyCode;
  final RecipientType type;
  final String institutionName; // e.g. "Access Bank", "MTN Mobile Money", "Kuda"
  final String accountNumber; // or phone number
  final String? routingCode; // Sort code or branch code
  final String? initials;

  const RecipientModel({
    required this.id,
    required this.fullName,
    required this.countryCode,
    required this.currencyCode,
    required this.type,
    required this.institutionName,
    required this.accountNumber,
    this.routingCode,
    this.initials,
  });

  String get displayInitials {
    if (initials != null && initials!.isNotEmpty) return initials!;
    final parts = fullName.trim().split(' ');
    if (parts.length >= 2) {
      return '${parts[0][0]}${parts[1][0]}'.toUpperCase();
    }
    return fullName.isNotEmpty ? fullName[0].toUpperCase() : '??';
  }

  static const List<RecipientModel> sampleRecipients = [];
}
