using Microsoft.AspNetCore.Mvc;
using TenderScoreAi.Models;
using TenderScoreAi.Services;

namespace TenderScoreAi.Controllers;

public class HomeController : Controller
{
    private const long MaxFileSize = 10 * 1024 * 1024;
    private readonly GeminiService _geminiService;

    public HomeController(GeminiService geminiService)
    {
        _geminiService = geminiService;
    }

    // GET: /
    public IActionResult Index()
    {
        return View();
    }

    // POST: /Home/Analyze
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Analyze(IFormFile? pdfFile)
    {
        // Validasi file kosong
        if (pdfFile == null || pdfFile.Length == 0)
        {
            TempData["Error"] = "Silakan pilih file PDF terlebih dahulu.";
            return RedirectToAction(nameof(Index));
        }

        if (pdfFile.Length > MaxFileSize)
        {
            TempData["Error"] = "Ukuran file maksimal 10 MB.";
            return RedirectToAction(nameof(Index));
        }

        if (!string.Equals(pdfFile.ContentType, "application/pdf", StringComparison.OrdinalIgnoreCase)
            || !string.Equals(Path.GetExtension(pdfFile.FileName), ".pdf", StringComparison.OrdinalIgnoreCase))
        {
            TempData["Error"] = "File yang diperbolehkan hanya PDF.";
            return RedirectToAction(nameof(Index));
        }

        try
        {
            await using var stream = new MemoryStream();
            await pdfFile.CopyToAsync(stream);
            var pdfBytes = stream.ToArray();

            if (pdfBytes.Length < 5
                || pdfBytes[0] != 0x25
                || pdfBytes[1] != 0x50
                || pdfBytes[2] != 0x44
                || pdfBytes[3] != 0x46
                || pdfBytes[4] != 0x2D)
            {
                TempData["Error"] = "File yang dipilih bukan PDF yang valid.";
                return RedirectToAction(nameof(Index));
            }

            var result = await _geminiService.AnalyzePdfAsync(
                new MemoryStream(pdfBytes),
                pdfFile.FileName);

            ViewBag.FileName = pdfFile.FileName;

            return View("Result", result);
        }
        catch (InvalidOperationException ex)
        {
            TempData["Error"] = ex.Message;

            return RedirectToAction(nameof(Index));
        }
        catch (Exception)
        {
            TempData["Error"] = "Gagal menganalisis dokumen. Silakan coba lagi.";

            return RedirectToAction(nameof(Index));
        }
    }

    public IActionResult Error()
    {
        return View();
    }
}