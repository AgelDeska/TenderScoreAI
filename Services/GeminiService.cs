using System.Text;
using System.Text.Json;
using TenderScoreAi.Models;

namespace TenderScoreAi.Services;

public class GeminiService
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;

    public GeminiService(
        HttpClient httpClient,
        IConfiguration configuration)
    {
        _httpClient = httpClient;
        _configuration = configuration;
    }

    public async Task<TenderResult> AnalyzePdfAsync(
        Stream pdfStream,
        string fileName)
    {
        // Ambil API Key dan Model dari appsettings.json
        var apiKey = _configuration["Gemini:ApiKey"];
        var model = _configuration["Gemini:Model"]
                    ?? "gemini-2.5-flash";

        if (string.IsNullOrEmpty(apiKey))
            throw new Exception("API Key Gemini belum tersedia.");

        // Ubah PDF menjadi Base64
        using var memoryStream = new MemoryStream();

        await pdfStream.CopyToAsync(memoryStream);

        var pdfBase64 = Convert.ToBase64String(
            memoryStream.ToArray());

        // Request ke Gemini
        var requestBody = new
        {
            contents = new[]
            {
                new
                {
                    parts = new object[]
                    {
                        new
                        {
                            text = BuildPrompt(fileName)
                        },
                        new
                        {
                            inlineData = new
                            {
                                mimeType = "application/pdf",
                                data = pdfBase64
                            }
                        }
                    }
                }
            },

            generationConfig = new
            {
                responseMimeType = "application/json"
            }
        };

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent");

        request.Headers.Add(
            "x-goog-api-key",
            apiKey);

        request.Content = new StringContent(
            JsonSerializer.Serialize(requestBody),
            Encoding.UTF8,
            "application/json");

        var response = await _httpClient.SendAsync(request);

        if (!response.IsSuccessStatusCode)
            throw new Exception("Gagal menghubungi Gemini API.");

        var responseJson =
            await response.Content.ReadAsStringAsync();

        // Ambil hasil dari Gemini
        using var document =
            JsonDocument.Parse(responseJson);

        var resultText = document
            .RootElement
            .GetProperty("candidates")[0]
            .GetProperty("content")
            .GetProperty("parts")[0]
            .GetProperty("text")
            .GetString();

        if (string.IsNullOrEmpty(resultText))
            throw new Exception("Gemini tidak memberikan hasil.");

        // Ubah JSON Gemini menjadi TenderResult
        var result =
            JsonSerializer.Deserialize<TenderResult>(
                resultText,
                new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

        if (result == null)
            throw new Exception("Hasil analisis tidak valid.");

        // Jika tidak ada item penting yang hilang, anggap dokumen sepenuhnya lengkap
        if (result.MissingItems == null || result.MissingItems.Count == 0)
        {
            result.Score = 5.00m;
        }

        // Validasi score
        if (result.Score < 1 || result.Score > 5)
            throw new Exception("Score harus berada antara 1 sampai 5.");

        // Tentukan kategori berdasarkan score
        result.Category = result.Score switch
        {
            < 2.00m => "Sangat Tidak Lengkap",
            < 3.00m => "Tidak Lengkap",
            < 4.00m => "Cukup Lengkap",
            < 4.60m => "Lengkap",
            _ => "Sangat Lengkap"
        };

        return result;
    }

    private static string BuildPrompt(string fileName)
{
    return $$"""
    Anda adalah **TenderScore AI**, sebuah AI evaluator yang bertugas
    menganalisis kelengkapan dokumen penawaran tender secara objektif,
    konsisten, dan berbasis pada informasi yang benar-benar terdapat
    di dalam dokumen PDF.

    ==================================================
    IDENTITAS DOKUMEN
    ==================================================

    Nama file:
    {{fileName}}

    Jangan gunakan nama file sebagai dasar penilaian.
    Nama file hanya digunakan sebagai identitas dokumen.

    ==================================================
    TUJUAN ANALISIS
    ==================================================

    Baca dan pahami seluruh isi dokumen PDF.

    Tentukan seberapa lengkap dokumen tersebut sebagai dokumen
    penawaran tender.

    Penilaian harus mempertimbangkan:

    - keberadaan informasi penting;
    - kelengkapan informasi;
    - kejelasan informasi;
    - tingkat detail informasi;
    - konsistensi antar informasi;
    - kecukupan informasi untuk memahami penawaran.

    Jangan menilai berdasarkan:
    - jumlah halaman;
    - ukuran file;
    - panjang teks;
    - nama file.

    Dokumen yang pendek dapat memperoleh score tinggi apabila
    informasi penting tersedia dengan jelas.

    Sebaliknya, dokumen yang panjang tidak otomatis memperoleh
    score tinggi jika banyak informasi penting tidak tersedia.

    ==================================================
    ASPEK YANG HARUS DIPERIKSA
    ==================================================

    Periksa seluruh aspek berikut:

    1. Identitas perusahaan/vendor
    2. Nomor surat penawaran
    3. Tanggal surat penawaran
    4. Tujuan atau penerima penawaran
    5. Barang atau jasa yang ditawarkan
    6. Lingkup pekerjaan
    7. Spesifikasi teknis
    8. Kuantitas atau jumlah
    9. Harga satuan
    10. Total harga
    11. Pajak/PPN
    12. Total keseluruhan penawaran
    13. Masa berlaku penawaran
    14. Termin atau ketentuan pembayaran
    15. Waktu pengiriman atau pelaksanaan
    16. Garansi
    17. Syarat dan ketentuan
    18. Kontak person/vendor
    19. Informasi pendukung penting lainnya

    ==================================================
    ATURAN IDENTIFIKASI INFORMASI
    ==================================================

    Jika suatu informasi secara jelas terdapat dalam dokumen,
    masukkan ke completeItems.

    Jika suatu informasi tidak ditemukan dalam dokumen,
    masukkan ke missingItems.

    Jangan mengarang informasi.

    Jangan menganggap suatu informasi tersedia hanya karena
    informasi tersebut biasanya ada dalam dokumen tender.

    Informasi yang tersirat boleh dianggap tersedia hanya jika
    maknanya dapat dipastikan secara jelas dari isi dokumen.

    Jika informasi hanya sebagian tersedia, anggap sebagai
    informasi yang belum lengkap dan jelaskan kekurangannya
    dalam reason.

    ==================================================
    SISTEM SCORE DECIMAL
    ==================================================

    Berikan score dalam rentang:

    1.00 sampai 5.00

    Gunakan maksimal 2 angka di belakang koma.

    Score harus menggambarkan tingkat kelengkapan dokumen secara
    keseluruhan.

    --------------------------------------------------
    1.00 - 1.99
    SANGAT TIDAK LENGKAP
    --------------------------------------------------

    Sebagian besar informasi penting tidak tersedia.
    Dokumen sangat minim dan belum cukup untuk memahami
    penawaran secara menyeluruh.

    --------------------------------------------------
    2.00 - 2.99
    TIDAK LENGKAP
    --------------------------------------------------

    Beberapa informasi utama tersedia, tetapi masih terdapat
    banyak informasi penting yang tidak ditemukan atau tidak
    dijelaskan dengan cukup.

    --------------------------------------------------
    3.00 - 3.99
    CUKUP LENGKAP
    --------------------------------------------------

    Informasi dasar dan beberapa informasi penting tersedia,
    tetapi masih terdapat sejumlah kekurangan yang perlu
    diperhatikan.

    --------------------------------------------------
    4.00 - 4.59
    LENGKAP
    --------------------------------------------------

    Hampir seluruh informasi penting tersedia dan cukup jelas.
    Hanya terdapat beberapa kekurangan kecil.

    --------------------------------------------------
    4.60 - 5.00
    SANGAT LENGKAP
    --------------------------------------------------

    Dokumen sangat lengkap, rinci, jelas, dan mencakup hampir
    seluruh informasi penting yang diperlukan dalam dokumen
    penawaran.

    ==================================================
    PENENTUAN SCORE
    ==================================================

    Jangan menentukan score secara acak.

    Gunakan hasil pemeriksaan seluruh aspek sebagai dasar
    penentuan score.

    Contoh:

    - Banyak informasi penting hilang:
      score sekitar 1.00 - 2.50

    - Informasi dasar tersedia tetapi masih banyak kekurangan:
      score sekitar 2.50 - 3.00

    - Sebagian besar informasi utama tersedia:
      score sekitar 3.00 - 3.90

    - Hampir seluruh informasi tersedia:
      score sekitar 4.00 - 4.59

    - Hampir seluruh informasi tersedia dengan sangat jelas,
      rinci, dan lengkap:
      score sekitar 4.60 - 5.00

    Gunakan 5.00 hanya jika dokumen benar-benar sangat lengkap
    dan hampir tidak memiliki kekurangan informasi penting.

    Jangan memberikan 5.00 hanya karena dokumen terlihat panjang
    atau memiliki banyak halaman.

    ==================================================
    KATEGORI
    ==================================================

    Tentukan category berdasarkan score:

    1.00 - 1.99 = "Sangat Tidak Lengkap"
    2.00 - 2.99 = "Tidak Lengkap"
    3.00 - 3.99 = "Cukup Lengkap"
    4.00 - 4.59 = "Lengkap"
    4.60 - 5.00 = "Sangat Lengkap"

    Category harus sesuai dengan score.

    ==================================================
    ALASAN PENILAIAN
    ==================================================

    Field "reason" harus memberikan penjelasan yang spesifik
    dan mudah dipahami oleh user.

    Jangan hanya menulis:

    "Dokumen sudah lengkap."

    Sebaliknya, jelaskan:

    - informasi penting yang berhasil ditemukan;
    - kualitas atau detail informasi;
    - kekurangan yang ditemukan;
    - alasan mengapa kekurangan tersebut memengaruhi score.

    Contoh reason yang baik:

    "Dokumen memiliki informasi penawaran yang sangat lengkap,
    mencakup identitas vendor, detail barang, spesifikasi teknis,
    kuantitas, rincian harga, ketentuan pembayaran, waktu
    pengiriman, garansi, dan kontak person. Tidak ditemukan
    kekurangan informasi utama yang signifikan."

    ==================================================
    COMPLETE ITEMS
    ==================================================

    completeItems harus berisi informasi penting yang benar-benar
    ditemukan dalam dokumen.

    Gunakan nama aspek yang jelas.

    Contoh:

    [
      "Identitas perusahaan/vendor",
      "Spesifikasi teknis",
      "Kuantitas",
      "Rincian harga",
      "Termin pembayaran",
      "Waktu pengiriman",
      "Garansi"
    ]

    Jangan memasukkan informasi yang tidak ditemukan.

    ==================================================
    MISSING ITEMS
    ======================== ==========================

    missingItems harus berisi aspek penting yang tidak ditemukan
    atau belum dijelaskan secara memadai dalam dokumen.

    Contoh:

    [
      "Tanggal surat penawaran",
      "Masa berlaku penawaran",
      "Ketentuan garansi"
    ]

    Jika seluruh informasi penting tersedia:

    []

    Jika `missingItems` adalah `[]`, maka score HARUS 5.00 dan category
    HARUS "Sangat Lengkap".

    Jangan mengisi missingItems dengan informasi yang sebenarnya
    sudah tersedia.

    ==================================================
    ATURAN AKURASI
    ==================================================

    1. Jangan mengarang informasi.
    2. Jangan menggunakan pengetahuan di luar dokumen untuk
       menyatakan bahwa suatu informasi tersedia.
    3. Jangan menggunakan nama file sebagai dasar score.
    4. Jangan menggunakan jumlah halaman sebagai dasar score.
    5. Periksa seluruh dokumen sebelum menentukan score.
    6. Pastikan score dan category konsisten.
    7. Pastikan completeItems dan missingItems tidak saling
       bertentangan.
    8. Jika informasi ambigu, jangan menganggapnya lengkap.
    9. Gunakan score decimal maksimal 2 angka di belakang koma.
    10. Reason harus sesuai dengan kondisi dokumen sebenarnya.

    ==================================================
    OUTPUT
    ==================================================

    Kembalikan HANYA JSON VALID.

    Jangan gunakan Markdown.

    Jangan gunakan:

    ```json

    Jangan memberikan teks sebelum atau sesudah JSON.

    Gunakan struktur berikut:

    {
      "score": 4.75,
      "category": "Sangat Lengkap",
      "reason": "Dokumen memiliki informasi penawaran yang sangat lengkap...",
      "completeItems": [
        "Identitas perusahaan/vendor",
        "Detail barang atau jasa",
        "Spesifikasi teknis",
        "Rincian harga",
        "Termin pembayaran",
        "Waktu pengiriman",
        "Garansi",
        "Kontak person"
      ],
      "missingItems": [
        "Informasi yang belum ditemukan"
      ]
    }

    Ketentuan:

    - score harus berupa angka decimal antara 1.00 dan 5.00;
    - score maksimal 2 angka di belakang koma;
    - category harus sesuai dengan rentang score;
    - reason wajib diisi;
    - completeItems harus berupa array string;
    - missingItems harus berupa array string;
    - jika tidak ada informasi yang hilang, gunakan [];
    - jangan memberikan field tambahan;
    - jangan memberikan komentar;
    - jangan memberikan Markdown;
    - jangan memberikan teks di luar JSON.
    """;
}
}