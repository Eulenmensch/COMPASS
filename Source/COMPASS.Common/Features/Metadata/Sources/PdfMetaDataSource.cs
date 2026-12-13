using COMPASS.Common.Features.ISBN;
using COMPASS.Infra.Avalonia.Barcode;
using COMPASS.Infra.IO;
using COMPASS.Infra.Logging;
using COMPASS.Infra.Preferences;
using ImageMagick;
using SkiaSharp;
using System.Diagnostics;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using UglyToad.PdfPig.Logging;
using COMPASS.Common.Domain;

namespace COMPASS.Common.Features.Metadata.Sources
{
    public class PdfMetadataSource : MetadataSource
    {
        private readonly IBarcodeDecoderService _barcodeDecoderService;

        public PdfMetadataSource(ILogger logger, IPreferencesService preferencesService, IBarcodeDecoderService barcodeDecoderService) :
            base(logger, preferencesService)
        {
            _barcodeDecoderService = barcodeDecoderService;
        }

        /// <summary>
        /// Number of pages at the start of the pdf to search for an ISBN, usually the copyright page
        /// </summary>
        private const int PagesToSearchAtStart = 5;
        /// <summary>
        /// Number of pages at the end of the pdf to search for an ISBN, usually the back cover
        /// </summary>
        private const int PagesToSearchAtEnd = 2;

        public override MetadataSourceType Type => MetadataSourceType.PDF;
        public override bool IsValidSource(SourceSet sources) => FileFormatUtils.IsPDFFile(sources.Path);

        public override async Task<SourceMetadata> GetMetadata(SourceSet sources, IList<Tag> availableTags, CancellationToken cancellationToken = default)
        {
            Debug.Assert(IsValidSource(sources), "Codex without pdf found in pdf source");

            SourceMetadata metaData = new();
            try
            {
                await Task.Run(() =>
                {
                    using Stream pdfStream = OpenPdfStream(sources.Path);
                    using PdfDocument pdfDoc = PdfDocument.Open(pdfStream, new ParsingOptions()
                    {
                        Logger = new PdfLogger(Logger),
                    });

                    metaData.Title = pdfDoc.Information.Title ?? string.Empty;
                    if (pdfDoc.Information.Author is not null)
                    {
                        metaData.Authors = [pdfDoc.Information.Author];
                    }
                    metaData.PageCount = pdfDoc.NumberOfPages;

                    // If it already has an ISBN, no need to check again
                    if (!string.IsNullOrEmpty(sources.ISBN)) return;

                    //Search for an ISBN in the text of the first and last pages
                    foreach (int pageNum in GetPagesToSearch(pdfDoc.NumberOfPages))
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        Page page = pdfDoc.GetPage(pageNum);
                        string? isbn = ISBNExtractor.FindISBN(ContentOrderTextExtractor.GetText(page));
                        if (!string.IsNullOrEmpty(isbn))
                        {
                            sources.ISBN = isbn;
                            return;
                        }
                    }

                    //Scanned pdfs have no text, but the back cover often has an ISBN barcode
                    if (pdfDoc.NumberOfPages > 1)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        string? isbn = FindISBNBarcode(sources.Path, pdfDoc.NumberOfPages - 1);
                        if (!string.IsNullOrEmpty(isbn))
                        {
                            sources.ISBN = isbn;
                        }
                    }
                }, cancellationToken);
            }

            catch (Exception ex)
            {
                //in case pdf is corrupt: PdfDocument.Open will throw error
                //in those cases: import the pdf without opening it
                Logger.Error($"Failed to read metadata from {Path.GetFileName(sources.Path)}", ex);
                Logger.Warn($"Failed to read metadata from {metaData.Title}");
            }

            return metaData;
        }

        /// <summary>
        /// Opens a pdf for reading with PdfPig.
        /// Using a filestream is way more performant than calling PdfDocument.Open() directly with the path,
        /// which would read the entire pdf immediately.
        /// However, when a pdf is missing its cross-reference table (for example when a download was cut off),
        /// PdfPig rebuilds it by seeking to every single byte of the file. On slow or virtual file systems
        /// (network drives, cloud sync folders) that can take hours, so those files are read into memory first.
        /// </summary>
        internal Stream OpenPdfStream(string path)
        {
            var fileStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (HasCrossReferenceOffset(fileStream))
            {
                return fileStream;
            }

            Logger.Warn($"{Path.GetFileName(path)} seems to be damaged or incomplete, metadata might be missing");
            using (fileStream)
            {
                var memoryStream = new MemoryStream();
                fileStream.CopyTo(memoryStream);
                memoryStream.Position = 0;
                return memoryStream;
            }
        }

        /// <summary>
        /// Checks if the end of a pdf contains the "startxref" keyword that points to its cross-reference table.
        /// </summary>
        internal static bool HasCrossReferenceOffset(Stream pdfStream)
        {
            const int tailLength = 2048; // the keyword should be in the last 1024 bytes, some margin for trailing junk
            byte[] keyword = "startxref"u8.ToArray();

            long start = Math.Max(0, pdfStream.Length - tailLength);
            pdfStream.Seek(start, SeekOrigin.Begin);
            byte[] tail = new byte[pdfStream.Length - start];
            pdfStream.ReadExactly(tail);
            pdfStream.Seek(0, SeekOrigin.Begin);

            return tail.AsSpan().IndexOf(keyword) >= 0;
        }

        /// <summary>
        /// Gets the 1-based page numbers to search for an ISBN: the first few pages, then the last few
        /// </summary>
        internal static IEnumerable<int> GetPagesToSearch(int pageCount)
        {
            var first = Enumerable.Range(1, Math.Min(PagesToSearchAtStart, pageCount));
            var last = Enumerable.Range(Math.Max(1, pageCount - PagesToSearchAtEnd + 1), Math.Min(PagesToSearchAtEnd, pageCount)).Reverse();
            return first.Concat(last).Distinct();
        }

        /// <summary>
        /// Renders a page of a pdf and looks for an ISBN barcode on it
        /// </summary>
        /// <param name="path">Path to the pdf</param>
        /// <param name="pageIndex">0-based index of the page</param>
        private string? FindISBNBarcode(string path, int pageIndex)
        {
            try
            {
                using var pdfStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
#pragma warning disable CA1416
                using SKBitmap page = PDFtoImage.Conversion.ToImage(pdfStream, pageIndex, options: BarcodeRenderOptions);
#pragma warning restore CA1416
                string? isbn = _barcodeDecoderService.DecodeISBN(page);
                if (isbn is not null)
                {
                    Logger.Info($"Found ISBN barcode in {Path.GetFileName(path)}");
                }
                return isbn;
            }
            catch (Exception ex)
            {
                Logger.Warn($"Failed to search for an ISBN barcode in {Path.GetFileName(path)}: {ex.Message}");
                return null;
            }
        }

        public override Task<IMagickImage<byte>?> FetchCover(SourceSet sources, CancellationToken cancellationToken = default)
        {
            //return false if the file doesn't exist
            if (!FileFormatUtils.IsPDFFile(sources.Path) ||
                !File.Exists(sources.Path))
            {
                return Task.FromResult<IMagickImage<byte>?>(null);
            }

            try //reading an image can throw exception if file can not be opened/read
            {
                using var pdfStream = new FileStream(sources.Path, FileMode.Open, FileAccess.Read, FileShare.Read);
                using var imageStream = new MemoryStream();
#pragma warning disable CA1416
                PDFtoImage.Conversion.SavePng(imageStream, pdfStream, options: ReadOptions);
#pragma warning restore CA1416
                imageStream.Position = 0;
                return Task.FromResult<IMagickImage<byte>?>(new MagickImage(imageStream));
            }
            catch (Exception ex)
            {
                string logMsg = $"Failed to generate cover from {Path.GetFileName(sources.Path)}";
                Logger.Error(logMsg, ex);
                return Task.FromResult<IMagickImage<byte>?>(null);
            }
        }

        private static PDFtoImage.RenderOptions? _readOptions;
        private static PDFtoImage.RenderOptions ReadOptions => _readOptions ??=
            new PDFtoImage.RenderOptions(
                BackgroundColor: SkiaSharp.SKColor.Parse("#FFFFFF"), //some pdf's are transparent, expecting a white page underneath
                Width: 850,
                WithAspectRatio: true);

        // Barcodes need a higher resolution than the cover to be readable
        private static PDFtoImage.RenderOptions? _barcodeRenderOptions;
        private static PDFtoImage.RenderOptions BarcodeRenderOptions => _barcodeRenderOptions ??=
            new PDFtoImage.RenderOptions(
                BackgroundColor: SkiaSharp.SKColor.Parse("#FFFFFF"),
                Width: 2000,
                WithAspectRatio: true);

        private class PdfLogger(ILogger logger) : ILog
        {
            public void Debug(string message) { } //Too much stuff I don't care about, don't log it
            public void Debug(string message, Exception ex) => logger.Debug(message, ex);
            public void Warn(string message) => logger.Warn(message);
            public void Error(string message) => logger.Error(message, new Exception());
            public void Error(string message, Exception ex) => logger.Error(message, ex);
        }
    }
}
