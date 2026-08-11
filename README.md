# TenderScore AI

TenderScore AI adalah aplikasi web pembelajaran untuk menganalisis kelengkapan dokumen penawaran tender dalam format PDF menggunakan Google Gemini. Aplikasi menerima file PDF, mengirimkannya ke layanan AI, lalu menampilkan skor kelengkapan beserta alasan, informasi yang ditemukan, dan informasi yang belum ditemukan.

> Aplikasi ini dibuat untuk pembelajaran. Hasil AI sebaiknya digunakan sebagai bantuan pemeriksaan awal, bukan sebagai satu-satunya dasar pengambilan keputusan tender.

## Tujuan Pembelajaran

Melalui proyek ini, kita dapat mempelajari:

- pola aplikasi **ASP.NET Core MVC**;
- penggunaan controller, model, dan Razor view;
- dependency injection dengan `HttpClient`;
- upload dan validasi file menggunakan `IFormFile`;
- pemanggilan REST API secara asynchronous;
- pengiriman file sebagai Base64 dalam request JSON;
- parsing dan validasi respons JSON dari AI;
- konfigurasi rahasia melalui `appsettings` atau environment variable;
- penanganan error dan perlindungan formulir dengan antiforgery token.

## Teknologi

- .NET 10
- ASP.NET Core MVC
- C# dengan nullable reference types
- Razor Views
- Google Gemini API
- HTML, CSS, dan JavaScript

## Struktur Folder Utama

```text
TenderScoreAi/
├── Controllers/
│   └── HomeController.cs       # Menerima request dan mengatur alur aplikasi
├── Models/
│   └── TenderResult.cs         # Bentuk data hasil analisis
├── Services/
│   └── GeminiService.cs        # Integrasi dengan Google Gemini API
├── Views/
│   ├── Home/
│   │   ├── Index.cshtml        # Form upload PDF
│   │   └── Result.cshtml       # Halaman hasil analisis
│   └── Shared/                 # Layout dan view bersama
├── wwwroot/                    # CSS, JavaScript, dan file statis
├── Program.cs                  # Registrasi service dan routing
├── appsettings.json            # Konfigurasi aplikasi
└── TenderScoreAi.csproj        # File proyek .NET
```

## Cara Kerja Sistem

```mermaid
flowchart TD
    A[Pengguna membuka halaman utama] --> B[Memilih file PDF]
    B --> C[HomeController memvalidasi file]
    C -->|Valid| D[GeminiService membaca file]
    D --> E[PDF diubah menjadi Base64]
    E --> F[Request dikirim ke Gemini API]
    F --> G[Respons JSON diterima]
    G --> H[Respons diparse menjadi TenderResult]
    H --> I[Result.cshtml menampilkan hasil]
    C -->|Tidak valid| J[Pesan error ditampilkan]
    F -->|Gagal| J
```

### 1. Pengguna mengunggah dokumen

Form pada `Views/Home/Index.cshtml` mengirim file dengan metode `POST` ke endpoint `/Home/Analyze`. `multipart/form-data` diperlukan agar file dapat dikirim ke server.

### 2. Controller melakukan validasi

`HomeController.Analyze` memeriksa beberapa hal:

- file harus tersedia dan tidak kosong;
- ukuran file maksimal 10 MB;
- ekstensi dan MIME type harus PDF;
- lima byte pertama harus memiliki signature `%PDF-`.

Validasi signature membantu mencegah file non-PDF yang hanya mengganti ekstensi namanya menjadi `.pdf`.

### 3. Service memanggil Gemini

`GeminiService` menjalankan pekerjaan integrasi API:

1. mengambil API key dan nama model dari konfigurasi;
2. membaca isi PDF ke memory stream;
3. mengubah byte PDF menjadi Base64;
4. membuat request `generateContent` dengan prompt dan data PDF;
5. meminta respons dalam format JSON;
6. mengirim request menggunakan `HttpClient` secara asynchronous.

Aplikasi tidak menyimpan file PDF ke database atau folder permanen.

### 4. Respons AI diproses

Respons Gemini berisi teks JSON yang kemudian diubah menjadi objek `TenderResult`:

```json
{
  "score": 4,
  "category": "Lengkap",
  "reason": "Sebagian besar informasi utama tersedia.",
  "completeItems": ["Identitas vendor", "Total harga"],
  "missingItems": ["Masa berlaku penawaran"]
}
```

Nilai `score` harus berupa bilangan bulat dari 1 sampai 5. Kategori ditentukan kembali oleh aplikasi berdasarkan skor agar konsisten:

| Skor | Kategori |
|---:|---|
| 1 | Sangat Tidak Lengkap |
| 2 | Tidak Lengkap |
| 3 | Cukup Lengkap |
| 4 | Lengkap |
| 5 | Sangat Lengkap |

## Persiapan

1. Instal [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).
2. Buat API key Gemini melalui [Google AI Studio](https://aistudio.google.com/).
3. Buka terminal pada folder yang berisi `TenderScoreAi.csproj`.
4. Pastikan koneksi internet tersedia karena analisis dilakukan oleh layanan Gemini.

## Konfigurasi API Key

Untuk pengembangan lokal, ubah `appsettings.Development.json` atau gunakan **User Secrets**. Contoh struktur konfigurasi:

```json
{
  "Gemini": {
    "ApiKey": "ISI_API_KEY_DI_SINI",
    "Model": "gemini-flash-latest"
  }
}
```

Jangan memasukkan API key sungguhan ke Git atau membagikannya di README. Alternatif menggunakan environment variable pada PowerShell:

```powershell
$env:Gemini__ApiKey = "ISI_API_KEY_DI_SINI"
$env:Gemini__Model = "gemini-flash-latest"
```

Nama konfigurasi bertingkat menggunakan dua garis bawah: `Gemini__ApiKey` dibaca sebagai `Gemini:ApiKey` oleh ASP.NET Core.

## Menjalankan Aplikasi

Pulihkan dependency dan jalankan aplikasi:

```powershell
dotnet restore
dotnet run
```

Berdasarkan `Properties/launchSettings.json`, alamat lokal yang tersedia adalah:

- HTTP: `http://localhost:5161`
- HTTPS: `https://localhost:7078`

Buka salah satu alamat tersebut pada browser, pilih PDF, lalu tekan tombol analisis.

Untuk membuat build tanpa menjalankan aplikasi:

```powershell
dotnet build
```

## Endpoint Utama

| Method | URL | Fungsi |
|---|---|---|
| GET | `/` | Menampilkan form upload |
| GET | `/Home/Index` | Menampilkan form upload |
| POST | `/Home/Analyze` | Memvalidasi dan menganalisis PDF |
| GET | `/Home/Error` | Menampilkan halaman error |

## Penjelasan Konsep Penting

### Dependency Injection

Pada `Program.cs`, `AddHttpClient<GeminiService>()` mendaftarkan `GeminiService` dan `HttpClient` ke dependency injection container. Controller kemudian menerima `GeminiService` melalui constructor, sehingga controller tidak perlu membuat service secara manual.

### Asynchronous Programming

Operasi yang menunggu proses I/O, seperti membaca upload dan memanggil API, menggunakan `async` dan `await`. Dengan demikian, thread server tidak perlu tertahan selama menunggu respons jaringan.

### Model Binding

Parameter `IFormFile? pdfFile` pada action controller diisi otomatis oleh ASP.NET Core dari input file yang memiliki atribut `name="pdfFile"`.

### Antiforgery Token

Form POST menyertakan `@Html.AntiForgeryToken()`, sedangkan action memakai `[ValidateAntiForgeryToken]`. Kombinasi ini membantu mencegah request palsu dari situs lain.

### Validasi Respons

Aplikasi tidak langsung mempercayai respons AI. JSON diparse, skor diperiksa agar berada pada rentang 1–5, alasan diwajibkan terisi, dan daftar hasil diinisialisasi jika null.

## Penanganan Error

Beberapa kondisi yang ditangani aplikasi:

- file kosong atau tidak dipilih;
- file lebih besar dari 10 MB;
- file bukan PDF atau signature PDF tidak valid;
- API key belum dikonfigurasi;
- koneksi ke Gemini gagal atau timeout;
- API key/model tidak valid;
- layanan AI sedang terkena rate limit;
- respons AI tidak sesuai format yang diharapkan.

Pesan error dikirim melalui `TempData`, lalu pengguna diarahkan kembali ke halaman upload.

## Batasan dan Pengembangan Lanjutan

- Skor AI dapat berubah tergantung isi dokumen dan respons model.
- PDF dikirim ke layanan eksternal, sehingga dokumen sensitif perlu ditangani sesuai kebijakan keamanan organisasi.
- Belum ada penyimpanan riwayat analisis.
- Belum ada autentikasi dan otorisasi pengguna.
- Pengujian unit dan integrasi dapat ditambahkan untuk controller serta `GeminiService`.
- Untuk produksi, API key sebaiknya disimpan pada secret manager, bukan file konfigurasi.
- Batas ukuran request, logging, retry terkontrol, dan rate limiting dapat diperkuat sebelum deployment produksi.

## Lisensi

Proyek ini digunakan sebagai bahan pembelajaran dan pengembangan internal.
