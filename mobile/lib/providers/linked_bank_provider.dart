import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../models/linked_bank_model.dart';
import '../services/api_service.dart';

class LinkedBankState {
  final List<LinkedBankModel> banks;
  final bool isLoading;

  const LinkedBankState({
    required this.banks,
    this.isLoading = false,
  });

  LinkedBankState copyWith({
    List<LinkedBankModel>? banks,
    bool? isLoading,
  }) {
    return LinkedBankState(
      banks: banks ?? this.banks,
      isLoading: isLoading ?? this.isLoading,
    );
  }
}

class LinkedBankNotifier extends StateNotifier<LinkedBankState> {
  LinkedBankNotifier() : super(const LinkedBankState(banks: [])) {
    fetchLinkedBanks();
  }

  Future<void> fetchLinkedBanks() async {
    try {
      final list = await ApiService.getLinkedBankAccounts();
      if (list.isNotEmpty) {
        final loaded = list
            .map((item) => LinkedBankModel.fromPlaidJson(item as Map<String, dynamic>))
            .toList();
        state = state.copyWith(banks: loaded, isLoading: false);
      }
    } catch (_) {
      // Keep initial banks if not signed in or in offline mode
    }
  }

  Future<bool> linkPlaidAccount({
    required String publicToken,
    required String institutionId,
    required String institutionName,
  }) async {
    state = state.copyWith(isLoading: true);
    try {
      await ApiService.exchangePlaidPublicToken(
        publicToken: publicToken,
        institutionId: institutionId,
        institutionName: institutionName,
      );
      await fetchLinkedBanks();
      return true;
    } catch (_) {
      state = state.copyWith(isLoading: false);
      rethrow;
    }
  }

  void addBank(LinkedBankModel bank) {
    state = state.copyWith(banks: [...state.banks, bank]);
  }

  void removeBank(String id) {
    state = state.copyWith(banks: state.banks.where((b) => b.id != id).toList());
  }
}

final linkedBankProvider = StateNotifierProvider<LinkedBankNotifier, LinkedBankState>((ref) {
  return LinkedBankNotifier();
});
