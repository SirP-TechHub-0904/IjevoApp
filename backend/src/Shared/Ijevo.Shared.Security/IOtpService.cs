namespace Ijevo.Shared.Security;

public interface IOtpService
{
    string GenerateNumericOtp(int length = 6);
    string HashOtp(string otp);
    bool VerifyOtp(string inputOtp, string storedHash);
}
