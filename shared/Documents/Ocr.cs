using Microsoft.JSInterop;

namespace CoCreative.Apps.Documents;

/// <param name="Confidence">How sure Tesseract is of the text, from 0 to 100: the average of the pages.</param>
public sealed record OcrResult(DocumentText Text, int Pages, double Confidence);

/// <summary>Recognises the text in an image or a scanned PDF.</summary>
public interface IOcr
{
    Task<OcrResult> ReadAsync(byte[] file, bool isPdf, Action<string>? progress);
}

/// <summary>Tesseract.js, in the browser. Its files are only downloaded at the first use. See wwwroot/ocr.js.</summary>
public sealed class TesseractOcr(IJSRuntime js) : IOcr
{
    private IJSObjectReference? _module;

    // Flat, because trimming only keeps this type for the conversion from JavaScript, not the types in it.
    // Boxes: page, left, top, right and bottom of each word.
    private sealed record OcrWords(string[] Texts, double[] Boxes, int Pages, double Confidence);

    public async Task<OcrResult> ReadAsync(byte[] file, bool isPdf, Action<string>? progress)
    {
        try
        {
            progress?.Invoke("Recognising the text. The first time, this downloads the text recognition…");
            _module ??= await js.InvokeAsync<IJSObjectReference>("import", "./_content/CoCreative.Apps.Documents/ocr.js");
            var words = await _module.InvokeAsync<OcrWords>("read", file, isPdf, PdfReader.MaxPages);
            var text = DocumentText.From(words.Texts.Select((word, i) => new PageWord(
                word, (int)words.Boxes[5 * i], words.Boxes[(5 * i) + 1], words.Boxes[(5 * i) + 2], words.Boxes[(5 * i) + 3], words.Boxes[(5 * i) + 4])));
            return new OcrResult(text, words.Pages, words.Confidence);
        }
        catch (JSException e)
        {
            throw new InvoiceException("This file couldn't be read. Use a PDF, a UBL invoice (XML) or a photo (JPEG or PNG).", e);
        }
    }
}
