# MyKicksBuddy - Handover Modul Penggajian V1

- **Branch:** `feat/payroll`
- **Target review:** PM / integrator
- **Tanggal validasi lokal:** 21 Desember 2026 (WIB)
- **Status:** regression lokal lulus; siap diajukan untuk review, **belum disetujui untuk produksi**.

## 1. Ringkasan fitur

- Master karyawan dengan gaji pokok, uang makan per hari hadir, tunjangan transport dan status aktif.
- Rekap absensi bulanan: hadir, sakit dibayar, izin dibayar, cuti dibayar, izin tidak dibayar, alfa. Data yang masuk payroll dikunci.
- Tarif insentif layanan dan penugasan item POS; kredit pekerjaan tervalidasi masuk sekali pada periode terkait.
- Pratinjau kalkulasi, input bonus/lembur/potongan beralasan, snapshot komponen, simpan dan batal draft.
- Lifecycle draft -> approved -> paid; persetujuan terpisah dari pembayaran; pengembalian approved ke draft sebelum pencatatan bayar.
- Pembayaran penuh melalui transfer atau tunai (pencatatan, bukan pemindahan uang otomatis); rekening transfer tersimpan tersamar, bukti opsional.
- Dashboard bulanan dengan filter status, detail payroll, riwayat individual dan riwayat slip, slip PDF, rekap PDF.
- Navigasi shared dashboard: sidebar desktop tetap, drawer hamburger pada viewport di bawah breakpoint 992 px; berlaku kepada admin dan kasir dengan menu Razor yang tetap sesuai peran.

## 2. Lingkup integrasi

ASP.NET Core MVC .NET 8, Dapper, MySQL 8.0.30 (lingkungan lokal). PDF menggunakan PDFsharp-MigraDoc 6.2.4 dan font Noto Sans embedded beserta lisensinya. Tidak ada transfer bank otomatis. Tidak ada perubahan AuthController yang disengaja.

Entry points: `/Employees`, `/Attendance`, `/Incentives`, `/WorkAssignments`, `/Payroll`, `/PayrollDocuments/History`.

Integrasi lintas modul: atribut status dan waktu pada POS/order log menjadi sumber validasi pekerjaan; `Extensions/PayrollServiceExtensions.cs` diregistrasikan pada Program.cs; menu pada Views/Shared/_DashboardLayout.cshtml. PM perlu mereview perubahan shared layout, Program.cs, .csproj dan .gitignore saat integrasi dengan branch lain.

## 3. Database dan konfigurasi

- File sumber migration: `Database/Migrations/001_payroll.sql`.
- Hanya untuk database dengan schema dasar yang kompatibel, payrolls kosong, dan objek migration belum tersedia. Verifikasi backup dan prasyarat di header sebelum menjalankan. DDL MySQL dapat commit implisit; hentikan bila ada error.
- **Jangan jalankan ulang** migration pada database yang sudah dimigrasi. Jangan gunakan DB produksi untuk regression ini.
- Koneksi lokal menggunakan environment variable `ConnectionStrings__DefaultConnection` dari konfigurasi privat yang sudah disiapkan. Jangan commit nilai connection string, password atau file pengaturan lokal.
- Bukti pembayaran pada `App_Data/payroll-proofs/` (di luar webroot), tidak ikut Git. Backup atau pemindahan data payroll sungguhan memerlukan pengelolaan DB dan file privat secara bersama.
- Data simulasi dan bukti pembayaran lokal tidak ikut source control.

## 4. Menjalankan proyek

1. Gunakan .NET SDK 8 dan MySQL lokal yang kompatibel. Siapkan konfigurasi privat dan schema/migration sesuai kondisi DB.
2. `dotnet restore`
3. `dotnet build`
4. `dotnet run --no-build`

Pada lingkungan pengujian user, aplikasi berjalan di http://localhost:5062 dengan environment Development. Peringatan port HTTPS lokal pernah muncul; konfigurasi HTTPS produksi tetap perlu direview.

## 5. Bukti hasil pengujian lokal

Berikut hasil terminal yang dilaporkan user pada 21 Desember 2026:

| Pemeriksaan | Hasil |
| --- | --- |
| Build proyek aktual | Lulus |
| Regression model, kalkulasi, otorisasi metadata, PDF, proof storage dan audit DB | 83 PASS / 0 FAIL |
| Audit database | Read-only |
| Jumlah orders / order_items | 7 / 13 |
| Jumlah payroll tercatat | 2 |
| Proof diabaikan dan tidak terlacak Git | Lulus |
| Migration sebagai file sumber | Tersedia (tidak ada warning migration hilang pada run terakhir) |

Contoh data fiktif Desember 2026 dari pengujian manual:

| Karyawan simulasi | Metode | Bruto | Potongan | Bersih/dibayar |
| --- | --- | ---: | ---: | ---: |
| EMP-001 (Andi) | Transfer | Rp3.481.000 | Rp215.385 | Rp3.265.615 |
| QA-PAY-001 (Budi Simulasi) | Tunai | Rp3.264.000 | Rp230.769 | Rp3.033.231 |
| Total | | Rp6.745.000 | Rp446.154 | Rp6.298.846 |

User mengonfirmasi pencatatan pembayaran transfer dan tunai, akses bukti transfer, slip individual, riwayat, filter, rekap PDF dan penolakan beberapa URL payroll untuk kasir. User juga mengonfirmasi pembatalan dan pembuatan ulang draft, penguncian absensi, kredit penugasan dan perbaikan responsive sidebar. Ini merupakan laporan uji lokal, bukan verifikasi independen dari lingkungan produksi.

Uji ulang saat integration review: login/role admin dan kasir termasuk akses URL langsung, POS dan tracking publik, return approved -> draft lalu approve ulang pada fixture baru (belum ada bukti khusus pengujian ini), resize desktop/mobile, lifecycle dan kemungkinan request concurrent. Jangan buat ulang payroll paid atau mengubah data simulasi secara paksa. Jangan menganggap audit read-only sebagai concurrency test.

## 6. Reproduksi regression

Arsip `Tahap_12_Regression_Testing.zip` pada direktori dokumen ini berisi harness yang digunakan dalam pengujian. Disimpan sebagai arsip agar sumber C# test tidak ikut terkompilasi oleh glob proyek utama. Ekstrak ke TEMP, bukan ke root repo.

Pada PowerShell dari root repo dengan branch feat/payroll dan koneksi DB test lokal yang sudah disiapkan:

```powershell
$tempQA = Join-Path $env:TEMP ("MkbPayrollQA-" + [guid]::NewGuid())
Expand-Archive "docs/payroll/Tahap_12_Regression_Testing.zip" -DestinationPath $tempQA
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$tempQA\Run-Tahap12.ps1" -ProjectRoot (Get-Location).Path
```

Harness asli memeriksa nama branch, project aktual, DB localhost bernama mykicksbuddy_db, dan fixture EMP-001 Desember 2026. Setelah merge, PM perlu menjalankan pada checkout branch feat/payroll atau mengadaptasi guard dengan sengaja. Pada DB fresh tanpa fixture, gunakan `-SkipDatabase` untuk tes kode saja; audit DB harus diverifikasi terpisah. Harness menyertakan checklist browser. Jangan memasukkan password di log pengujian.

## 7. Blocker dan batasan produksi

1. **Blocker autentikasi:** hasil audit terakhir melaporkan dua akun staf aktif dengan password hash kosong. PM perlu memperbaiki verifikasi password/hash dan akun terkait, kemudian menguji login dan authorization. Jangan gunakan data asli atau deploy sebelum temuan ditangani.
2. Proof storage lokal sudah diuji signature, ukuran, akses privat dan traversal; belum merupakan audit keamanan lengkap. Siapkan kontrol akses produksi, pemindaian file, backup, retensi dan strategi storage yang sesuai.
3. Modul administratif V1 belum mengotomatisasi PPh 21, BPJS, THR, dan semua hak normatif. Validasi kebijakan payroll nyata secara terpisah.
4. Pengembalian approval ke draft belum memiliki audit log append-only khusus.
5. Konfirmasi simulasi periode berjalan hanya untuk Development sesuai kebijakan aplikasi.
6. Audit ini bukan penetration test, uji race condition menyeluruh, audit kepatuhan, atau jaminan produksi.

## 8. Checklist PM

- [ ] Review PR/branch feat/payroll dan selesaikan konflik lintas modul.
- [ ] Review migration, backup, dan konfigurasi lingkungan.
- [ ] Tangani blocker autentikasi.
- [ ] Jalankan build dan regression sesuai fixture; uji POS/tracking, role, UI responsive dan lifecycle payroll.
- [ ] Pastikan konfigurasi privat dan bukti pembayaran tidak masuk source control.
- [ ] Merge oleh PM setelah review; deployment produksi hanya setelah blocker dan persyaratan operasional terpenuhi.
