namespace Ijevo.Application.DTOs.Pin;

public record SetPinRequestDto(
    string Pin
);

public record ChangePinRequestDto(
    string OldPin,
    string NewPin
);

public record VerifyPinRequestDto(
    string Pin
);

public record VerifyPinResponseDto(
    bool Success,
    string Message,
    int AttemptsRemaining = 3
);

public record ConfirmPinResetDto(
    string Code,
    string NewPin
);

public record PinStatusDto(
    bool HasPin,
    bool IsLocked,
    int AttemptsRemaining,
    int LockoutMinutesRemaining
);
