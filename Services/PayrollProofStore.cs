using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using MyKicksBuddy.Models.Payroll;

namespace MyKicksBuddy.Services;

public sealed class PayrollProofStore
{
    public const long MaxBytes = 5L * 1024 * 1024;
    private readonly string _root;
    public PayrollProofStore(IWebHostEnvironment env) =>
        _root = Path.Combine(env.ContentRootPath, "App_Data", "payroll-proofs");

    private static string? ValidExtension(byte[] header, int count, string originalExtension)
    {
        var ext = originalExtension.ToLowerInvariant();
        if ((ext == ".jpg" || ext == ".jpeg") && count >= 3 &&
            header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF) return ".jpg";
        if (ext == ".png" && count >= 8 &&
            header.AsSpan(0,8).SequenceEqual(new byte[] {137,80,78,71,13,10,26,10})) return ".png";
        if (ext == ".pdf" && count >= 5 &&
            header.AsSpan(0,5).SequenceEqual(new byte[] {37,80,68,70,45})) return ".pdf";
        return null;
    }

    public async Task<string?> SaveAsync(IFormFile? proof, CancellationToken ct)
    {
        if (proof is null) return null;
        if (proof.Length < 1 || proof.Length > MaxBytes)
            throw new PayrollRuleException("Bukti pembayaran harus berukuran 1 byte sampai 5 MB.");
        using var input = proof.OpenReadStream();
        var header = new byte[8];
        var read = 0;
        while (read < header.Length)
        {
            var n = await input.ReadAsync(header.AsMemory(read),ct);
            if (n == 0) break;
            read += n;
        }
        var ext = ValidExtension(header,read,Path.GetExtension(proof.FileName));
        if (ext is null) throw new PayrollRuleException("Bukti harus berupa file JPG, PNG, atau PDF dengan format yang sesuai.");
        Directory.CreateDirectory(_root);
        var key = Guid.NewGuid().ToString("N") + ext;
        var path = Path.Combine(_root,key);
        var created = false;
        try
        {
            await using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, true))
            {
                created = true;
                await output.WriteAsync(header.AsMemory(0,read),ct);
                long count = read;
                var buffer = new byte[65536];
                while (true)
                {
                    var n = await input.ReadAsync(buffer.AsMemory(),ct);
                    if (n == 0) break;
                    count += n;
                    if (count > MaxBytes) throw new PayrollRuleException("Bukti melebihi batas 5 MB.");
                    await output.WriteAsync(buffer.AsMemory(0,n),ct);
                }
                if (count != proof.Length) throw new PayrollRuleException("Bukti pembayaran tidak lengkap.");
                await output.FlushAsync(ct);
            }
            return key;
        }
        catch
        {
            if (created) TryDelete(key);
            throw;
        }
    }

    public FileStream? Open(string? key)
    {
        if (!IsValidKey(key)) return null;
        var path = Path.Combine(_root,key!);
        if (!File.Exists(path)) return null;
        return new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
    }

    public void TryDelete(string? key)
    {
        if (!IsValidKey(key)) return;
        try { File.Delete(Path.Combine(_root,key!)); }
        catch (IOException) { /* Orphan stays private for later reconciliation. */ }
        catch (UnauthorizedAccessException) { }
    }

    private static bool IsValidKey(string? key) => key is not null &&
        Regex.IsMatch(key, @"\A[0-9a-f]{32}\.(jpg|png|pdf)\z");
}
