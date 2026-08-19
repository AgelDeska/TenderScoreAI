using System.Net;
using System.Text;
using System.Text.Json;
using TenderScoreAi.Models;

namespace TenderScoreAi.Services;

public class GeminiService
{
    private const int MaxAttempts = 3;
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;
    private readonly ILogger<GeminiService> _logger;

    public GeminiService(
        HttpClient httpClient,
        IConfiguration configuration,
        ILogger<GeminiService> logger)
    {
        _httpClient = httpClient;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<TenderResult> AnalyzePdfAsync(
        Stream pdfStream,
        string fileName)
    {
        var apiKey = _configuration["Gemini:ApiKey"];
        var model = _configuration["Gemini:Model"]
                    ?? "gemini-2.5-flash";

        if (string.IsNullOrEmpty(apiKey))
            throw new Exception("API Key Gemini belum tersedia.");

        using var memoryStream = new MemoryStream();
        await pdfStream.CopyToAsync(memoryStream);

        var pdfBase64 = Convert.ToBase64String(memoryStream.ToArray());
        var requestBody = new
        {
            contents = new[]
            {
                new
                {
                    parts = new object[]
                    {
                        new { text = BuildPrompt(fileName) },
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

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            _logger.LogInformation("Gemini API attempt {Attempt}/{MaxAttempts}", attempt, MaxAttempts);

            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent");

            request.Headers.Add("x-goog-api-key", apiKey);
            request.Content = new StringContent(
                JsonSerializer.Serialize(requestBody),
                Encoding.UTF8,
                "application/json");

            try
            {
                using var response = await _httpClient.SendAsync(request);

                if (response.IsSuccessStatusCode)
                {
                    _logger.LogInformation("Gemini API request successful");

                    var responseJson = await response.Content.ReadAsStringAsync();
                    using var document = JsonDocument.Parse(responseJson);

                    var resultText = document
                        .RootElement
                        .GetProperty("candidates")[0]
                        .GetProperty("content")
                        .GetProperty("parts")[0]
                        .GetProperty("text")
                        .GetString();

                    if (string.IsNullOrEmpty(resultText))
                        throw new Exception("Gemini tidak memberikan hasil.");

                    var result = JsonSerializer.Deserialize<TenderResult>(
                        resultText,
                        new JsonSerializerOptions
                        {
                            PropertyNameCaseInsensitive = true
                        });

                    if (result == null)
                        throw new Exception("Hasil analisis tidak valid.");

                    if (result.MissingItems == null || result.MissingItems.Count == 0)
                    {
                        result.Score = 5.00m;
                    }

                    if (result.Score < 1 || result.Score > 5)
                        throw new Exception("Score harus berada antara 1 sampai 5.");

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

                var errorBody = await response.Content.ReadAsStringAsync();
                var statusText = FormatHttpStatus(response.StatusCode);

                _logger.LogWarning("Gemini API returned {StatusCode}", (int)response.StatusCode);
                _logger.LogWarning("Gemini API response body: {ResponseBody}", string.IsNullOrWhiteSpace(errorBody) ? "<empty>" : errorBody);

                if (IsTransientStatus(response.StatusCode) && attempt < MaxAttempts)
                {
                    var delaySeconds = attempt == 1 ? 2 : 4;
                    _logger.LogWarning("Retrying Gemini API in {DelaySeconds} seconds...", delaySeconds);
                    await Task.Delay(TimeSpan.FromSeconds(delaySeconds));
                    continue;
                }

                if (IsTransientStatus(response.StatusCode))
                {
                    throw new InvalidOperationException(
                        $"Gemini API tidak tersedia setelah 3 percobaan. Status: {statusText}."
                    );
                }

                throw new InvalidOperationException(
                    $"Gemini API gagal. Status: {statusText}. Response: {errorBody}"
                );
            }
            catch (HttpRequestException ex)
            {
                if (attempt < MaxAttempts)
                {
                    var delaySeconds = attempt == 1 ? 2 : 4;
                    _logger.LogWarning(ex, "Gemini API request exception on attempt {Attempt}/{MaxAttempts}. Retrying in {DelaySeconds} seconds...", attempt, MaxAttempts, delaySeconds);
                    await Task.Delay(TimeSpan.FromSeconds(delaySeconds));
                    continue;
                }

                _logger.LogError(ex, "Gemini API failed after {MaxAttempts} attempts.", MaxAttempts);
                throw new InvalidOperationException("Gemini API tidak dapat dijangkau setelah 3 percobaan.", ex);
            }
        }

        throw new InvalidOperationException("Gemini API gagal setelah 3 percobaan.");
    }

    private static bool IsTransientStatus(HttpStatusCode statusCode)
    {
        return statusCode is HttpStatusCode.ServiceUnavailable
            or HttpStatusCode.TooManyRequests
            or HttpStatusCode.InternalServerError
            or HttpStatusCode.BadGateway;
    }

    private static string FormatHttpStatus(HttpStatusCode statusCode)
    {
        return statusCode switch
        {
            HttpStatusCode.BadRequest => "400 Bad Request",
            HttpStatusCode.Unauthorized => "401 Unauthorized",
            HttpStatusCode.Forbidden => "403 Forbidden",
            HttpStatusCode.NotFound => "404 Not Found",
            HttpStatusCode.TooManyRequests => "429 Too Many Requests",
            HttpStatusCode.InternalServerError => "500 Internal Server Error",
            HttpStatusCode.BadGateway => "502 Bad Gateway",
            HttpStatusCode.ServiceUnavailable => "503 Service Unavailable",
            _ => $"{(int)statusCode} {statusCode}"
        };
    }

    private static string BuildPrompt(string fileName)
    {
        return $$"""
        Anda adalah TenderScore AI, AI evaluator untuk memeriksa kelengkapan dan ketepatan dokumen penawaran tender.

        Nama file:
        {{fileName}}

        TUGAS UTAMA:
        Baca dan periksa SELURUH isi PDF, termasuk teks, tabel, dan elemen visual seperti tanda tangan, cap/stempel, serta bagian pengesahan.

        Jangan menggunakan nama file, jumlah halaman, panjang teks, atau pengetahuan dari luar PDF sebagai dasar penilaian.

        ==================================================
        ASPEK WAJIB DIPERIKSA
        ==================================================

        1. IDENTITAS PENAWAR
           - Nama perusahaan/vendor
           - Alamat
           - Kontak
           - NPWP jika tersedia

        2. IDENTITAS SURAT
           - Nomor surat
           - Tanggal
           - Perihal

        3. PENERIMA PENAWARAN
           - Nama PT/instansi penerima
           - Alamat/tujuan

        4. BARANG/JASA
           - Deskripsi barang/jasa
           - Spesifikasi
           - Kuantitas
           - Harga satuan
           - Total harga

        5. NILAI PENAWARAN
           - Subtotal
           - Pajak/PPN
           - Total keseluruhan
           - Terbilang jika tersedia

        6. SYARAT PENAWARAN
           - Masa berlaku
           - Termin/metode pembayaran
           - Waktu pengiriman/pelaksanaan
           - Garansi
           - Ketentuan harga

        7. PENGESAHAN PIHAK PENAWAR
           - Nama penandatangan
           - Jabatan
           - Tanda tangan
           - Cap/stempel perusahaan penawar

        ==================================================
        STATUS
        ==================================================

        Gunakan hanya 3 status:

        "Ada"
        = Informasi tersedia dan sesuai.

        "Tidak Ada"
        = Informasi tidak ditemukan dalam PDF.

        "Kurang Tepat"
        = Informasi tersedia tetapi tidak lengkap, tidak jelas,
          tidak sesuai, atau terdapat ketidakkonsistenan dengan
          informasi lain dalam PDF.

        Jika status "Kurang Tepat", reason WAJIB menjelaskan
        masalahnya berdasarkan isi PDF saja.

        Contoh:
        "Total keseluruhan tidak sesuai dengan hasil penjumlahan
        subtotal dan PPN yang tercantum dalam dokumen."

        Jangan membuat alasan yang tidak didukung isi PDF.

        ==================================================
        PEMERIKSAAN TANDA TANGAN DAN CAP
        ==================================================

        Yang wajib diperiksa adalah PENGESAHAN PIHAK PENAWAR.

        Identifikasi terlebih dahulu perusahaan mana yang menjadi
        PENAWAR berdasarkan isi surat.

        Jangan menganggap tanda tangan atau cap/stempel PT PENERIMA
        sebagai kewajiban, kecuali dokumen secara jelas menyatakan
        bahwa hal tersebut diwajibkan.

        Periksa elemen visual PDF.

        Jika tanda tangan atau cap/stempel terlihat secara visual,
        statusnya "Ada" meskipun tidak terbaca sebagai teks.

        Jika terlihat tetapi tidak jelas, terpotong, atau tidak dapat
        dipastikan, gunakan "Kurang Tepat".

        Gunakan "Tidak Ada" hanya jika setelah memeriksa seluruh PDF,
        elemen tersebut benar-benar tidak ditemukan.

        ==================================================
        ATURAN SCORE
        ==================================================

        Score berada pada rentang 1.00 sampai 5.00.

        Gunakan maksimal 2 angka di belakang koma.

        Score harus berupa ANGKA JSON, bukan string.

        Contoh:
        "score": 4.25

        Penilaian:
        1.00 - 1.99 = Sangat Tidak Lengkap
        2.00 - 2.99 = Tidak Lengkap
        3.00 - 3.99 = Cukup Lengkap
        4.00 - 4.59 = Lengkap
        4.60 - 5.00 = Sangat Lengkap

        Score harus mempertimbangkan:
        - kelengkapan informasi;
        - ketepatan informasi;
        - konsistensi data;
        - kelengkapan harga;
        - kelengkapan syarat penawaran;
        - pengesahan pihak penawar.

        Jika terdapat kesalahan atau ketidaksesuaian angka,
        informasi, atau data antarbagian dokumen, gunakan status
        "Kurang Tepat" dan pertimbangkan dampaknya terhadap score.

        Jangan memberikan score 5.00 jika masih terdapat kesalahan
        atau ketidaksesuaian informasi penting.

        ==================================================
        COMPLETE ITEMS
        ==================================================

        completeItems hanya berisi aspek yang statusnya "Ada".

        Format berupa array string.

        Contoh:
        "completeItems": [
            "Identitas perusahaan/vendor",
            "Nomor dan tanggal surat",
            "Detail barang/jasa"
        ]

        ==================================================
        MISSING ITEMS
        ==================================================

        missingItems berisi aspek yang statusnya:

        - "Tidak Ada"; atau
        - "Kurang Tepat".

        Format berupa array string.

        Untuk "Kurang Tepat", tuliskan nama aspek beserta
        masalah utamanya secara singkat.

        Contoh:
        "missingItems": [
            "Total keseluruhan penawaran tidak sesuai dengan subtotal dan PPN",
            "Cap/stempel pihak penawar tidak ditemukan"
        ]

        ==================================================
        REASON
        ==================================================

        Reason harus memberikan kesimpulan singkat mengenai:

        - informasi utama yang sudah tersedia;
        - kekurangan yang ditemukan;
        - kesalahan atau ketidaksesuaian penting;
        - alasan score yang diberikan.

        Reason harus sepenuhnya berdasarkan isi PDF.

        ==================================================
        OUTPUT
        ==================================================

        Kembalikan HANYA JSON VALID.

        Jangan menggunakan Markdown.
        Jangan menggunakan ```json.
        Jangan memberikan teks sebelum atau sesudah JSON.

        Format WAJIB:

        {
          "score": 4.25,
          "category": "Lengkap",
          "reason": "Dokumen memuat sebagian besar informasi utama penawaran, namun terdapat beberapa ketidaksesuaian yang perlu diperbaiki.",
          "completeItems": [
            "Identitas perusahaan/vendor",
            "Identitas surat",
            "Penerima penawaran",
            "Detail barang/jasa",
            "Syarat dan ketentuan",
            "Pengesahan pihak penawar"
          ],
          "missingItems": [
            "Total keseluruhan penawaran tidak sesuai dengan subtotal dan PPN"
          ]
        }

        ATURAN OUTPUT:
        - score harus berupa angka, contoh 4.25.
        - Maksimal 2 angka desimal.
        - category harus sesuai dengan score.
        - completeItems harus berupa array string.
        - missingItems harus berupa array string.
        - Gunakan hanya status "Ada", "Tidak Ada", atau "Kurang Tepat" dalam proses penilaian.
        - Jangan memasukkan status ke dalam JSON item karena completeItems dan missingItems hanya berupa array string.
        - Jangan menambahkan field selain score, category, reason, completeItems, dan missingItems.
        - Jangan mengarang informasi.
        - Jangan menggunakan informasi dari luar PDF.
        - Periksa seluruh halaman sebelum menentukan hasil.
        """;
    }
}