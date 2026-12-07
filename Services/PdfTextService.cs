using System.Text;
using UglyToad.PdfPig;

namespace PUPaperTracker.Services;

// Saves an uploaded PDF to wwwroot/uploads and reads all text out of it
public class PdfTextService
{
    private readonly IWebHostEnvironment _env;

    public PdfTextService(IWebHostEnvironment env) => _env = env;

    public async Task<(string FileName, string Text)> SaveAndExtractAsync(IFormFile file)
    {
        var folder = Path.Combine(_env.WebRootPath, "uploads");
        Directory.CreateDirectory(folder);

        var storedName = $"{Guid.NewGuid()}.pdf";
        var path = Path.Combine(folder, storedName);

        await using (var stream = new FileStream(path, FileMode.Create))
        {
            await file.CopyToAsync(stream);
        }

        try
        {
            var sb = new StringBuilder();
            using (var pdf = PdfDocument.Open(path))
            {
                foreach (var page in pdf.GetPages())
                    sb.Append(page.Text).Append(' ');
            }

            var text = sb.ToString();
            if (text.Trim().Length < 50)
                throw new InvalidDataException("No readable text was found. Scanned/image-only PDFs are not supported.");

            return (storedName, text);
        }
        catch (Exception ex)
        {
            File.Delete(path);
            if (ex is InvalidDataException) throw;
            throw new InvalidDataException("The file could not be read. Make sure it is a valid, text-based PDF.");
        }
    }

    public void Delete(string storedName)
    {
        if (string.IsNullOrEmpty(storedName)) return;   // sample entries have no file
        var path = Path.Combine(_env.WebRootPath, "uploads", storedName);
        if (File.Exists(path)) File.Delete(path);
    }
}
