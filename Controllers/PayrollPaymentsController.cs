using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;
using MyKicksBuddy.Models.Payroll;
using MyKicksBuddy.Repositories;
using MyKicksBuddy.Services;
using MySqlConnector;

namespace MyKicksBuddy.Controllers;

[Authorize(Roles = "admin")]
[ResponseCache(Duration=0, Location=ResponseCacheLocation.None, NoStore=true)]
public sealed class PayrollPaymentsController : Controller
{
    private readonly PayrollPaymentRepository _repo;
    private readonly PayrollProofStore _proofs;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<PayrollPaymentsController> _log;

    public PayrollPaymentsController(PayrollPaymentRepository repo,PayrollProofStore proofs,
        IWebHostEnvironment env,ILogger<PayrollPaymentsController> log)
    { _repo=repo; _proofs=proofs; _env=env; _log=log; }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [NonAction] // Superseded by fixed monthly payroll.
    public async Task<IActionResult> Approve(PayrollOperationInput input,CancellationToken ct)
    {
        if(!Admin(out var admin)) return Forbid();
        if(!Valid(input)) return BadRequest("Payroll tidak valid.");
        try
        {
            await _repo.ApproveAsync(input,admin,_env.IsDevelopment(),ct);
            TempData["Success"]="Payroll disetujui. Pembayaran belum dicatat.";
            return Back(input,false);
        }
        catch(PayrollRuleException ex) { TempData["Error"]=ex.Message; }
        catch(MySqlException ex)
        {
            _log.LogError("Gagal menyetujui payroll: kode {Code}",ex.Number);
            TempData["Error"]="Persetujuan belum dapat dikonfirmasi. Periksa status payroll dan coba lagi bila masih draft.";
        }
        return Back(input,true);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(7*1024*1024)]
    [RequestFormLimits(MultipartBodyLengthLimit=6*1024*1024)]
    [NonAction] // Superseded by fixed monthly payroll.
    public async Task<IActionResult> Pay(PayrollPaymentInput input,CancellationToken ct)
    {
        if(!Admin(out var admin)) return Forbid();
        if(!Valid(input)) return BadRequest("Payroll tidak valid.");
        if(!ModelState.IsValid)
        {
            TempData["Error"]="Periksa metode, tanggal, nama bank dan empat digit terakhir rekening.";
            return Back(input,true);
        }

        string? key=null;
        try
        {
            if(!input.Confirm) throw new PayrollRuleException("Konfirmasi pembayaran wajib diisi.");
            var development=_env.IsDevelopment();
            PayrollPaymentPolicy.ValidatePaymentDate(input,AttendancePeriod.Today,development);
            PayrollPaymentPolicy.MaskDestination(input);
            key=await _proofs.SaveAsync(input.Proof,ct);
            await _repo.PayAsync(input,admin,development,key,ct);
            TempData["Success"]="Pembayaran gaji berhasil dicatat. Tidak ada transfer uang otomatis.";
            return Back(input,false);
        }
        catch(PayrollRuleException ex)
        {
            // Business-rule exceptions occur before database commit.
            _proofs.TryDelete(key);
            TempData["Error"]=ex.Message;
        }
        catch(MySqlException ex)
        {
            // Commit outcome may be ambiguous. Keep any proof private to avoid losing a
            // file referenced by a committed record; reconcile unreferenced files later.
            _log.LogError("Pencatatan pembayaran membutuhkan peninjauan: MySQL {Code}",ex.Number);
            TempData["Error"]="Status pembayaran belum dapat dikonfirmasi. Periksa detail payroll sebelum mencoba lagi.";
        }
        catch(IOException)
        {
            _log.LogError("Gagal menyimpan berkas bukti payroll {PayrollId}",input.PayrollId);
            TempData["Error"]="Bukti pembayaran tidak dapat disimpan. Periksa penyimpanan dan status payroll.";
        }
        catch(UnauthorizedAccessException)
        {
            _log.LogError("Akses penyimpanan bukti payroll ditolak");
            TempData["Error"]="Penyimpanan bukti tidak dapat diakses.";
        }
        return Back(input,true);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [NonAction] // Superseded by fixed monthly payroll.
    public async Task<IActionResult> ReturnDraft(PayrollOperationInput input,CancellationToken ct)
    {
        if(!Admin(out _)) return Forbid();
        if(!Valid(input)) return BadRequest("Payroll tidak valid.");
        try
        {
            await _repo.ReturnDraftAsync(input,ct);
            TempData["Success"]="Payroll dikembalikan ke draft. Belum ada pembayaran.";
        }
        catch(PayrollRuleException ex){TempData["Error"]=ex.Message;}
        catch(MySqlException ex)
        {
            _log.LogError("Gagal mengembalikan draft: kode {Code}",ex.Number);
            TempData["Error"]="Perubahan status belum dapat dikonfirmasi. Periksa kembali detail payroll.";
        }
        return RedirectToAction("Detail","Payroll",new{id=input.PayrollId});
    }

    [HttpGet]
    public async Task<IActionResult> DownloadProof(ulong id,CancellationToken ct)
    {
        if(!Admin(out _)) return Forbid();
        var proof=await _repo.ProofAsync(id,ct);
        if(proof is null || string.IsNullOrWhiteSpace(proof.StorageKey)) return NotFound();
        try
        {
            var stream=_proofs.Open(proof.StorageKey);
            if(stream is null) return NotFound("Bukti belum tersedia pada penyimpanan.");
            Response.Headers["X-Content-Type-Options"]="nosniff";
            return File(stream,"application/octet-stream","bukti-payroll-"+id+Path.GetExtension(proof.StorageKey));
        }
        catch(IOException) { return NotFound("Bukti belum tersedia pada penyimpanan."); }
        catch(UnauthorizedAccessException) { return NotFound(); }
    }

    private bool Admin(out ulong id)=>ulong.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier),out id)&&id>0;
    private static bool Valid(PayrollOperationInput input)=>input.EmployeeId>0&&input.PayrollId>0&&AttendancePeriod.IsValid(input.Year,input.Month);
    private IActionResult Back(PayrollOperationInput input,bool reopen)=>RedirectToAction("Index","Payroll",new
    { year=input.Year,month=input.Month,operationId=reopen?(ulong?)input.PayrollId:null });
}
