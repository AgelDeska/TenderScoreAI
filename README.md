# TenderScore AI

TenderScore AI adalah aplikasi web berbasis ASP.NET Core MVC yang dibuat untuk mengevaluasi kelengkapan dokumen penawaran tender dalam format PDF. Aplikasi ini menggunakan Google Gemini untuk membaca isi dokumen, memeriksa informasi penting, dan menghasilkan skor evaluasi yang mencerminkan tingkat kelengkapan dokumen.

> Proyek ini dibuat sebagai studi kasus edukasi untuk memahami integrasi ASP.NET Core MVC dengan AI generatif, validasi file upload, dan parsing respons JSON dari API eksternal.

## Tujuan aplikasi

Aplikasi ini bertujuan untuk membantu pengguna:

- mengunggah dokumen tender dalam format PDF;
- memastikan file yang diupload valid dan aman untuk diproses;
- menganalisis kelengkapan informasi penting di dalam dokumen;
- menampilkan skor, kategori, alasan evaluasi, serta daftar item yang sudah lengkap dan yang belum lengkap;
- memberikan gambaran awal mengenai kualitas dokumen tender sebelum proses tender lanjut dilakukan.

## Teknologi yang digunakan

- .NET 10
- ASP.NET Core MVC
- Razor Views
- C#
- Google Gemini API
- Bootstrap
- HTML, CSS, JavaScript

## Struktur folder proyek

```text
TenderScoreAi/
├── Controllers/
│   └── HomeController.cs
├── Models/
│   └── TenderResult.cs
├── Services/
│   └── GeminiService.cs
├── Views/
│   ├── Home/
│   │   ├── Index.cshtml
│   │   └── Result.cshtml
│   └── Shared/
│       └── _Layout.cshtml
├── wwwroot/
│   ├── css/
│   ├── js/
│   └── Images/
├── appsettings.json
├── appsettings.Development.json
├── Program.cs
├── TenderScoreAi.csproj
├── README.md
├── Properties/
│   └── launchSettings.json
├── obj/
└── bin/
```

## Penjelasan per folder

### 1. Controllers
Folder `Controllers` berisi kelas yang menangani permintaan web. Pada proyek ini, `HomeController` menangani halaman utama, validasi PDF, dan pemanggilan proses analisis.

### 2. Models
Folder `Models` berisi struktur data yang digunakan untuk hasil evaluasi. `TenderResult` adalah model utama yang menyimpan skor, kategori, alasan, item lengkap, dan item yang kurang.

### 3. Services
Folder `Services` berisi logika integrasi dengan API eksternal. `GeminiService` bertugas untuk:

- membaca file PDF;
- mengubah file menjadi Base64;
- mengirim request ke Google Gemini;
- menerima respons JSON;
- mengubah hasil JSON menjadi model C#.

### 4. Views
Folder `Views` berisi tampilan UI aplikasi. `Index.cshtml` adalah halaman upload PDF, sedangkan `Result.cshtml` menampilkan hasil analisis.

### 5. wwwroot
Folder `wwwroot` berisi aset frontend seperti CSS, JavaScript, dan gambar. Folder ini dipakai oleh ASP.NET Core untuk melayani file statis.

### 6. Program.cs
File `Program.cs` adalah titik masuk aplikasi ASP.NET Core. Di sini berisi konfigurasi MVC, dependency injection, dan routing aplikasi.

### 7. appsettings.json
File ini berisi konfigurasi aplikasi, termasuk API key Gemini dan pengaturan umum.

## Alur kerja aplikasi

```mermaid
flowchart TD
    A[User membuka halaman utama] --> B[Upload file PDF]
    B --> C[Validasi file]
    C --> D[GeminiService membaca file pdf]
    D --> E[Convert PDF ke Base64]
    E --> F[Request dikirim ke Gemini API]
    F --> G[Response JSON diterima]
    G --> H[Hasil diparse ke TenderResult]
    H --> I[Hasil ditampilkan di halaman result]
```

### Tahap 1: Upload PDF
Pengguna membuka halaman utama dan memilih file PDF dari perangkat. Form upload mengirim file ke server menggunakan `multipart/form-data`.

### Tahap 2: Validasi input
Sebelum diproses, file diperiksa apakah:

- file tidak kosong;
- ukuran file tidak lebih dari 10 MB;
- file memiliki ekstensi `.pdf`;
- MIME type sesuai PDF;
- file benar-benar PDF dengan signature `%PDF-`.

### Tahap 3: Pemanggilan Gemini API
`GeminiService` menangani request ke API Gemini. Prosesnya meliputi:

1. membaca isi file PDF ke `MemoryStream`;
2. mengubah isi PDF menjadi string base64;
3. membangun request JSON yang berisi prompt serta data PDF;
4. mengirim request ke endpoint `generateContent`;
5. menerima respons BERFORMAT JSON.

### Tahap 4: Parsing hasil
Respons AI kemudian diproses ke objek C# `TenderResult`.

Model tersebut berisi:

- `Score` untuk skor akhir
- `Category` untuk kategori hasil
- `Reason` untuk alasan penilaian
- `CompleteItems` untuk item yang ditemukan
- `MissingItems` untuk item yang belum lengkap

## Struktur model hasil

```csharp
public class TenderResult
{
    public decimal Score { get; set; }
    public string Category { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public List<string> CompleteItems { get; set; } = new();
    public List<string> MissingItems { get; set; } = new();
}
```

## Skala penilaian

| Score | Kategori |
|---:|---|
| 1.00 - 1.99 | Sangat Tidak Lengkap |
| 2.00 - 2.99 | Tidak Lengkap |
| 3.00 - 3.99 | Cukup Lengkap |
| 4.00 - 4.59 | Lengkap |
| 4.60 - 5.00 | Sangat Lengkap |

Jika seluruh informasi penting sudah ada dan tidak ada item kritis yang hilang, aplikasi menetapkan skor 5.00.

## Persiapan project

### Prasyarat

- .NET 10 SDK
- koneksi internet
- akun Google AI Studio untuk mendapatkan API key Gemini

### Konfigurasi API key

Pada file `appsettings.Development.json` atau `appsettings.json`, tambahkan konfigurasi berikut:

```json
{
  "Gemini": {
    "ApiKey": "PASTE_YOUR_API_KEY_HERE",
    "Model": "gemini-2.5-flash"
  }
}
```

Atau lewat environment variable:

```powershell
$env:Gemini__ApiKey = "PASTE_YOUR_API_KEY_HERE"
$env:Gemini__Model = "gemini-2.5-flash"
```

> Hindari menyimpan API key asli di repository publik atau hasil push ke GitHub.

## Menjalankan aplikasi

Masuk ke folder project lalu jalankan:

```powershell
dotnet restore
dotnet run
```

Setelah server berjalan, buka URL berikut di browser:

- `http://localhost:5161`
- `https://localhost:7078`

## Endpoint utama

| Method | URL | Keterangan |
|---|---|---|
| GET | `/home` | Halaman upload PDF |
| POST | `/home/analyze` | Mengirim file PDF untuk diproses |
| GET | `/Home/Error` | Halaman error aplikasi |

## Contoh output hasil

```json
{
  "score": 5.0,
  "category": "Sangat Lengkap",
  "reason": "Dokumen memiliki seluruh informasi penting yang dibutuhkan dan tidak ditemukan kekurangan signifikan.",
  "completeItems": [
    "Identitas perusahaan/vendor",
    "Nomor surat penawaran",
    "Tanggal surat penawaran",
    "Detail barang atau jasa",
    "Spesifikasi teknis",
    "Rincian harga",
    "Termin pembayaran",
    "Waktu pengiriman",
    "Kontak person"
  ],
  "missingItems": []
}
```

## Keuntungan dan keterbatasan

### Keuntungan

- cocok untuk pembelajaran AI + ASP.NET Core
- dapat dipakai untuk mengecek dokumen tender secara cepat
- mendorong pemahaman tentang API dan JSON parsing
- memudahkan melihat pola evaluasi berbasis konteks dokumen

### Keterbatasan

- hasil evaluasi tergantung kualitas prompt dan model AI
- AI bisa menghasilkan interpretasi yang kurang presisi jika dokumen tidak jelas
- belum ada database untuk menyimpan riwayat analisis
- belum ada autentikasi, user management, atau sistem log yang lengkap

## Catatan penting

- Aplikasi ini bergantung pada Gemini API eksternal.
- File PDF tidak disimpan ke database untuk kebutuhan utama aplikasi.
- Hasil dari AI bersifat alat bantu, sehingga tetap perlu dikonfirmasi secara manual oleh user.

## Lisensi

Proyek ini dibuat untuk pembelajaran dan pengembangan aplikasi evaluasi kelengkapan dokumen tender berbasis AI.
