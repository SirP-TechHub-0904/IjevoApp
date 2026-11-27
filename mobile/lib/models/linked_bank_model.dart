class LinkedBankModel {
  final String id;
  final String bankName;
  final String sortCode;
  final String accountNumber; // e.g. "•••• 5591"
  final bool isConnected;
  final bool isDefault;

  const LinkedBankModel({
    required this.id,
    required this.bankName,
    required this.sortCode,
    required this.accountNumber,
    this.isConnected = true,
    this.isDefault = false,
  });

  factory LinkedBankModel.fromPlaidJson(Map<String, dynamic> json) {
    return LinkedBankModel(
      id: json['id']?.toString() ?? '',
      bankName: json['institutionName'] ?? json['accountName'] ?? 'Linked Bank',
      sortCode: json['accountSubtype'] ?? 'Open Banking',
      accountNumber: '•••• ${json['accountMask'] ?? '0000'}',
      isConnected: true,
      isDefault: json['isDefault'] == true,
    );
  }

  static const List<LinkedBankModel> initialBanks = [];
}
