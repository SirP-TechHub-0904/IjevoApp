using System.Security.Cryptography;
using System.Text;

namespace Ijevo.Shared.Security;

/// <summary>
/// Cryptographically secure numeric OTP generator and constant-time verifier.
/// </summary>
public class OtpService : IOtpService
{
    public string GenerateNumericOtp(int length = 6)
    {
        if (length < 4 || length > 10)
            throw new ArgumentOutOfRangeException(nameof(length), "OTP length must be between 4 and 10.");

        var sb = new StringBuilder(length);
        byte[] buffer = new byte[4];

        for (int i = 0; i < length; i++)
        {
            RandomNumberGenerator.Fill(buffer);
            uint randomUint = BitConverter.ToUInt32(buffer, 0);
            sb.Append(randomUint % 10);
        }

        return sb.ToString();
    }

    public string HashOtp(string otp)
    {
        if (string.IsNullOrWhiteSpace(otp))
            throw new ArgumentException("OTP cannot be empty.", nameof(otp));

        byte[] inputBytes = Encoding.UTF8.GetBytes(otp);
        byte[] hash = SHA256.HashData(inputBytes);
        return Convert.ToHexString(hash);
    }

    public bool VerifyOtp(string inputOtp, string storedHash)
    {
        if (string.IsNullOrWhiteSpace(inputOtp) || string.IsNullOrWhiteSpace(storedHash))
            return false;

        string computedHash = HashOtp(inputOtp);
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(computedHash),
            Encoding.UTF8.GetBytes(storedHash)
        );
    }
}
