using System.Globalization;
using System.Security.Cryptography;
using DACS_Nhom19.Data;
using DACS_Nhom19.Models;
using DACS_Nhom19.Options;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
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
    private readonly ApplicationDbContext _db;
    private readonly TimeProvider _clock;
    private DateTimeOffset UtcNow => _clock.GetUtcNow();

    public AttendanceQrService(
        IDataProtectionProvider provider,
        IOptions<AttendanceOptions> options,
        ApplicationDbContext db,
        TimeProvider? clock = null)
    {
        _protector = provider.CreateProtector("DACS_Nhom19.Attendance.Qr.v2");
        _options = options.Value;
        _db = db;
        _clock = clock ?? TimeProvider.System;
    }

    public async Task<string> CreateAsync(string loai, int creatorAccountId,
        string? previousToken = null)
    {
        if (loai != "Vào" && loai != "Ra")
            throw new ArgumentException("Loại chấm công không hợp lệ.");

        var now = UtcNow;
        // Giữ payload gọn để QR dễ đọc hơn trên camera điện thoại.
        var expires = DateTimeOffset.FromUnixTimeSeconds(
            now.AddSeconds(_options.QrLifetimeSeconds).ToUnixTimeSeconds());
        var nonce = Guid.NewGuid().ToString("N");
        string token = _protector.Protect(
            $"{(loai == "Vào" ? "I" : "O")}|{expires.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)}|{nonce}");

        await using var transaction = await _db.Database.BeginTransactionAsync();
        var previous = Read(previousToken);
        if (previous != null)
        {
            // Chỉ thu hồi mã cũ do chính người quản lý này cấp.
            await _db.MaQrChamCongs.Where(x => x.Nonce == previous.Nonce
                && x.TaoBoi == creatorAccountId && x.DaDungLucUtc == null && x.HuyLucUtc == null)
                .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.HuyLucUtc, now.UtcDateTime));
        }

        _db.MaQrChamCongs.Add(new MaQrChamCong
        {
            Nonce = nonce, Loai = loai, TaoBoi = creatorAccountId,
            TaoLucUtc = now.UtcDateTime, HetHanUtc = expires.UtcDateTime
        });
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
        return token;
    }

    public AttendanceQrPayload? Read(string? token)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 4096)
            return null;
        try
        {
            string[] fields = _protector.Unprotect(token).Split('|');
            if (fields.Length != 3 || (fields[0] != "I" && fields[0] != "O")
                || !long.TryParse(fields[1], NumberStyles.None, CultureInfo.InvariantCulture, out long seconds)
                || !Guid.TryParseExact(fields[2], "N", out _))
                return null;
            var expiry = DateTimeOffset.FromUnixTimeSeconds(seconds);
            if (expiry <= UtcNow) return null;
            return new AttendanceQrPayload(fields[0] == "I" ? "Vào" : "Ra", expiry, fields[2]);
        }
        catch (CryptographicException) { return null; }
        catch (FormatException) { return null; }
        catch (ArgumentOutOfRangeException) { return null; }
    }

    public async Task<bool> IsUsableAsync(string? token)
    {
        var payload = Read(token);
        if (payload == null) return false;
        var now = UtcNow.UtcDateTime;
        return await _db.MaQrChamCongs.AsNoTracking().AnyAsync(x =>
            x.Nonce == payload.Nonce && x.Loai == payload.Loai && x.HetHanUtc > now
            && x.DaDungLucUtc == null && x.HuyLucUtc == null);
    }

    internal async Task<bool> TryConsumeAsync(AttendanceQrPayload payload,
        int accountId, int assignmentId)
    {
        // Phải nằm trong cùng transaction với giờ quét và nhật ký gốc.
        if (_db.Database.CurrentTransaction == null)
            throw new InvalidOperationException("Cần transaction để sử dụng QR chấm công.");
        var now = UtcNow.UtcDateTime;
        int changed = await _db.MaQrChamCongs.Where(x =>
            x.Nonce == payload.Nonce && x.Loai == payload.Loai && x.HetHanUtc > now
            && x.DaDungLucUtc == null && x.HuyLucUtc == null)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.DaDungLucUtc, now)
                .SetProperty(x => x.MaTaiKhoanSuDung, accountId)
                .SetProperty(x => x.MaPhanCong, assignmentId));
        return changed == 1;
    }
}
