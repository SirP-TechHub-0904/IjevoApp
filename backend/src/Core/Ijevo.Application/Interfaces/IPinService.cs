using Ijevo.Application.DTOs.Pin;

namespace Ijevo.Application.Interfaces;

public interface IPinService
{
    Task<PinStatusDto> GetPinStatusAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<(bool Success, string Message)> SetPinAsync(Guid userId, SetPinRequestDto request, CancellationToken cancellationToken = default);
    Task<(bool Success, string Message)> ChangePinAsync(Guid userId, ChangePinRequestDto request, CancellationToken cancellationToken = default);
    Task<VerifyPinResponseDto> VerifyPinAsync(Guid userId, string pin, CancellationToken cancellationToken = default);
    Task<(bool Success, string Message)> RequestPinResetOtpAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<(bool Success, string Message)> ConfirmPinResetAsync(Guid userId, ConfirmPinResetDto request, CancellationToken cancellationToken = default);
}
