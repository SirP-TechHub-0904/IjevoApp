import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../models/wallet_model.dart';
import '../services/api_service.dart';

class WalletState {
  final List<WalletModel> wallets;
  final bool isLoading;

  const WalletState({
    required this.wallets,
    this.isLoading = false,
  });

  WalletModel? get gbpWallet => wallets.cast<WalletModel?>().firstWhere(
        (w) => w?.currencyCode == 'GBP',
        orElse: () => null,
      );

  WalletModel? get ngnWallet => wallets.cast<WalletModel?>().firstWhere(
        (w) => w?.currencyCode == 'NGN',
        orElse: () => null,
      );

  WalletState copyWith({
    List<WalletModel>? wallets,
    bool? isLoading,
  }) {
    return WalletState(
      wallets: wallets ?? this.wallets,
      isLoading: isLoading ?? this.isLoading,
    );
  }
}

class WalletNotifier extends StateNotifier<WalletState> {
  WalletNotifier()
      : super(
          const WalletState(
            wallets: [],
            isLoading: true,
          ),
        ) {
    fetchWallets();
  }

  Future<void> fetchWallets() async {
    try {
      final list = await ApiService.getWallets();
      if (list.isNotEmpty) {
        final loaded = list.map((item) {
          final code = (item['currency'] ?? 'GBP').toString().toUpperCase();
          String symbol = '£';
          String name = 'British Pound';
          String country = 'GB';

          if (code == 'NGN') {
            symbol = '₦';
            name = 'Nigerian Naira';
            country = 'NG';
          } else if (code == 'EUR') {
            symbol = '€';
            name = 'Euro';
            country = 'EU';
          } else if (code == 'USD') {
            symbol = '\$';
            name = 'US Dollar';
            country = 'US';
          } else if (code == 'GHS') {
            symbol = 'GH₵';
            name = 'Ghanaian Cedi';
            country = 'GH';
          }

          return WalletModel(
            id: item['id']?.toString() ?? 'w_${code.toLowerCase()}',
            currencyCode: code,
            currencySymbol: symbol,
            currencyName: name,
            countryCode: country,
            balance: (item['balance'] as num?)?.toDouble() ?? 0.0,
            isDefault: item['isDefault'] == true,
          );
        }).toList();

        state = state.copyWith(wallets: loaded, isLoading: false);
      } else {
        state = state.copyWith(wallets: [], isLoading: false);
      }
    } catch (_) {
      state = state.copyWith(wallets: [], isLoading: false);
    }
  }

  Future<void> addFunds(String walletId, double amount, {String paymentMethod = 'Bank Transfer'}) async {
    try {
      await ApiService.deposit(
        walletId: walletId,
        amount: amount,
        paymentMethod: paymentMethod,
      );
      await fetchWallets();
    } catch (_) {
      // Optimistic update fallback
      state = state.copyWith(
        wallets: state.wallets.map((w) {
          if (w.id == walletId) {
            return w.copyWith(balance: w.balance + amount);
          }
          return w;
        }).toList(),
      );
    }
  }

  Future<bool> convertFunds({
    required String fromCurrency,
    required String toCurrency,
    required double fromAmount,
    required double rate,
  }) async {
    try {
      await ApiService.convertCurrency(
        sourceCurrency: fromCurrency,
        destinationCurrency: toCurrency,
        amount: fromAmount,
      );
      await fetchWallets();
      return true;
    } catch (_) {
      final fromWallet = state.wallets.firstWhere((w) => w.currencyCode == fromCurrency);
      if (fromWallet.balance < fromAmount) return false;

      final toAmount = fromAmount * rate;

      state = state.copyWith(
        wallets: state.wallets.map((w) {
          if (w.currencyCode == fromCurrency) {
            return w.copyWith(balance: w.balance - fromAmount);
          }
          if (w.currencyCode == toCurrency) {
            return w.copyWith(balance: w.balance + toAmount);
          }
          return w;
        }).toList(),
      );
      return true;
    }
  }

  void addNewWallet(WalletModel newWallet) {
    if (!state.wallets.any((w) => w.currencyCode == newWallet.currencyCode)) {
      state = state.copyWith(wallets: [...state.wallets, newWallet]);
    }
  }
}

final walletProvider = StateNotifierProvider<WalletNotifier, WalletState>((ref) {
  return WalletNotifier();
});
