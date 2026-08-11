using System.Net;
using System.Text;
using System.Text.Json;
using TenderScoreAi.Models;

namespace TenderScoreAi.Services;

public class GeminiService
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;

    public GeminiService(HttpClient httpClient, IConfiguration configuration)
    {
        _httpClient = httpClient;
        _httpClient.Timeout = TimeSpan.FromMinutes(3);
        _configuration = configuration;
    }

    public async Task<TenderResult> AnalyzePdfAsync(Stream pdfStream, string fileName)
    {
        var apiKey = _configuration["Gemini:ApiKey"];
        var model = _configuration["Gemini:Model"] ?? "gemini-flash-latest";

        if (string.IsNullOrWhiteSpace(apiKey) || apiKey == "YOUR_GEMINI_API_KEY")
        {
            throw new InvalidOperationException("API Gemini belum dikonfigurasi.");
        }

        using var memoryStream = new MemoryStream();
        await pdfStream.CopyToAsync(memoryStream);

        var requestBody = new
        {
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new object[]
                    {
                        new { text = BuildPrompt() },
                        new
                        {
                            inlineData = new
                            {
                                mimeType = "application/pdf",
                                data = Convert.ToBase64String(memoryStream.ToArray())
                            }
                        }
                    }
                }
            },
            generationConfig = new { responseMimeType = "application/json" }
        };

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(model)}:generateContent");
        request.Headers.Add("x-goog-api-key", apiKey);
        request.Content = new StringContent(JsonSerializer.Serialize(requestBody), Encoding.UTF8, "application/json");

        HttpResponseMessage response;
        try
        {
            response = await _httpClient.SendAsync(request);
        }
        catch (TaskCanceledException)
        {
            throw new InvalidOperationException("Layanan AI terlalu lama merespons. Silakan coba lagi.");
        }
        catch (HttpRequestException)
        {
            throw new InvalidOperationException("Gagal menghubungi layanan AI. Silakan coba lagi.");
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                throw new InvalidOperationException(response.StatusCode switch
                {
                    HttpStatusCode.BadRequest => "Permintaan analisis tidak valid.",
                    HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "API Gemini tidak dapat digunakan. Periksa konfigurasi API key.",
                    HttpStatusCode.NotFound => "Model Gemini tidak tersedia. Perbarui konfigurasi Gemini:Model.",
                    HttpStatusCode.TooManyRequests => "Layanan AI sedang sibuk. Silakan coba lagi beberapa saat lagi.",
                    _ => "Gagal menghubungi layanan AI. Silakan coba lagi."
                });
            }

            return ParseResult(await response.Content.ReadAsStringAsync());
        }
    }

    private static TenderResult ParseResult(string responseContent)
    {
        try
        {
            using var document = JsonDocument.Parse(responseContent);
            var text = document.RootElement.GetProperty("candidates")[0]
                .GetProperty("content").GetProperty("parts")[0]
                .GetProperty("text").GetString();

            if (string.IsNullOrWhiteSpace(text))
            {
                throw new InvalidOperationException("Layanan AI tidak memberikan hasil analisis.");
            }

            text = text.Trim();
            if (text.StartsWith("```", StringComparison.Ordinal))
            {
                text = text.Trim('`').Trim();
                if (text.StartsWith("json", StringComparison.OrdinalIgnoreCase))
                {
                    text = text[4..].Trim();
                }
            }

            var result = JsonSerializer.Deserialize<TenderResult>(text, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (result == null || result.Score is < 1 or > 5 || string.IsNullOrWhiteSpace(result.Reason))
            {
                throw new InvalidOperationException("Hasil analisis AI tidak valid.");
            }

            result.Category = result.Score switch
            {
                1 => "Sangat Tidak Lengkap",
                2 => "Tidak Lengkap",
                3 => "Cukup Lengkap",
                4 => "Lengkap",
                5 => "Sangat Lengkap",
                _ => result.Category
            };
            result.CompleteItems ??= new List<string>();
            result.MissingItems ??= new List<string>();
            return result;
        }
        catch (InvalidOperationException)
        {
            throw;
        }
        catch (Exception)
        {
            throw new InvalidOperationException("Hasil analisis AI tidak dapat diproses.");
        }
    }

    private static string BuildPrompt() => """
        Anda adalah evaluator dokumen penawaran tender. Analisis isi PDF ini, bukan nama file, untuk menilai kelengkapan informasi.
        Periksa: identitas perusahaan/vendor, nomor surat penawaran, tanggal surat, tujuan penawaran, detail barang/jasa, lingkup pekerjaan, spesifikasi teknis, kuantitas, harga satuan, total harga, pajak/PPN, total keseluruhan, masa berlaku penawaran, termin pembayaran, waktu pengiriman/pelaksanaan, garansi, syarat dan ketentuan, kontak person, dan informasi pendukung lainnya.
        Hanya masukkan informasi yang benar-benar ditemukan ke completeItems. Masukkan yang tidak ditemukan ke missingItems. Jangan mengarang. Nilai score berdasarkan kelengkapan informasi: 1 Sangat Tidak Lengkap, 2 Tidak Lengkap, 3 Cukup Lengkap, 4 Lengkap, 5 Sangat Lengkap. Dokumen singkat tetap dapat bernilai 5 jika seluruh informasi penting tersedia.
        Kembalikan hanya JSON valid tanpa markdown atau teks tambahan dengan struktur: {"score":5,"category":"Sangat Lengkap","reason":"...","completeItems":["..."],"missingItems":["..."]}. Score harus integer 1-5, reason tidak boleh kosong, dan kedua daftar harus array string.
        """;
}