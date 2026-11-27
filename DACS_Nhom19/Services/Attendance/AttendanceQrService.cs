using System.Security.Cryptography;
using System.Text.Json;
using DACS_Nhom19.Options;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;

namespace DACS_Nhom19.Services.Attendance;

public sealed record AttendanceQrPayload(
    string Loai,
    DateTimeOffset HetHanUtc,
    string Nonce);

public sealed class AttendanceQrService
{
    private readonly IDataProtector _protector;
    private readonly AttendanceOptions _options;

    public AttendanceQrService(
        IDataProtectionProvider provider,
        IOptions<AttendanceOptions> options)
    {
        _protector = provider.CreateProtector(
            "DACS_Nhom19.Attendance.Qr.v1");

        _options = options.Value;
    }

    public string Create(string loai)
    {
        if (loai != "Vào" && loai != "Ra")
        {
            throw new ArgumentException(
                "Loại chấm công không hợp lệ.");
        }

        var payload = new AttendanceQrPayload(
            loai,
            DateTimeOffset.UtcNow.AddSeconds(
                _options.QrLifetimeSeconds),
            Guid.NewGuid().ToString("N"));

        return _protector.Protect(
            JsonSerializer.Serialize(payload));
    }

    public AttendanceQrPayload? Read(string? token)
    {
        if (string.IsNullOrWhiteSpace(token) ||
            token.Length > 4096)
        {
            return null;
        }

        try
        {
            var json = _protector.Unprotect(token);

            var payload =
                JsonSerializer.Deserialize<AttendanceQrPayload>(json);

            if (payload == null)
                return null;

            if (payload.Loai != "Vào" && payload.Loai != "Ra")
                return null;

            if (payload.HetHanUtc <= DateTimeOffset.UtcNow)
                return null;

            return payload;
        }
        catch (CryptographicException)
        {
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}