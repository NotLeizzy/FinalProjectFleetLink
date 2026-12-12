using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using FleetLink.Wpf.Controls;
using Microsoft.Win32;
using PdfSharp;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;

namespace FleetLink.Wpf.Helpers;

public sealed record ReportPdfMetadata(
    string BranchName,
    string DateRangeText,
    string GeneratedByName,
    string GeneratedByRole,
    DateTime GeneratedAt);

public static class ReportPdfExporter
{
    private static readonly XColor NavyColor = XColor.FromArgb(0x0F, 0x29, 0x42);
    private static readonly XColor AccentOrangeColor = XColor.FromArgb(0xF5, 0xA6, 0x23);
    private static readonly XColor MutedColor = XColor.FromArgb(0x6B, 0x7C, 0x8F);
    private static readonly XColor BorderColor = XColor.FromArgb(0xE2, 0xE8, 0xF0);
    private static readonly XColor ZebraColor = XColor.FromArgb(0xF8, 0xFA, 0xFC);
    private static readonly XColor TotalsBackgroundColor = XColor.FromArgb(0xF1, 0xF5, 0xF9);

    private static readonly object FontLock = new();
    private static bool _fontResolverInitialized;

    static ReportPdfExporter()
    {
        EnsureFontResolver();
    }

    public static void EnsureFontResolver()
    {
        lock (FontLock)
        {
            if (_fontResolverInitialized)
            {
                return;
            }

            GlobalFontSettings.FontResolver ??= new SegoeUiFontResolver();
            _fontResolverInitialized = true;
        }
    }

    public static void Export(ReportResult report, ReportPdfMetadata metadata, string filePath)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        EnsureFontResolver();

        using var document = new PdfDocument();
        document.Info.Title = $"FleetLink - {report.Title}";
        document.Info.Author = metadata.GeneratedByName;
        document.Info.Creator = "FleetLink";

        var landscape = report.Columns.Count > 6;
        const double margin = 36;
        const double footerHeight = 26;
        const double rowHeight = 20;
        const double headerRowHeight = 24;

        var fontOptions = new XPdfFontOptions(PdfFontEncoding.Unicode);
        var brandFont = new XFont("Segoe UI", 16, XFontStyleEx.Bold, fontOptions);
        var titleFont = new XFont("Segoe UI", 13, XFontStyleEx.Bold, fontOptions);
        var metaFont = new XFont("Segoe UI", 8.5, XFontStyleEx.Regular, fontOptions);
        var metaBoldFont = new XFont("Segoe UI", 8.5, XFontStyleEx.Bold, fontOptions);
        var tableHeaderFont = new XFont("Segoe UI", 8, XFontStyleEx.Bold, fontOptions);
        var cellFont = new XFont("Segoe UI", 8, XFontStyleEx.Regular, fontOptions);
        var totalsFont = new XFont("Segoe UI", 8, XFontStyleEx.Bold, fontOptions);
        var emptyFont = new XFont("Segoe UI", 10, XFontStyleEx.Regular, fontOptions);
        var footerFont = new XFont("Segoe UI", 8, XFontStyleEx.Regular, fontOptions);

        var navyBrush = new XSolidBrush(NavyColor);
        var mutedBrush = new XSolidBrush(MutedColor);
        var orangeBrush = new XSolidBrush(AccentOrangeColor);
        var zebraBrush = new XSolidBrush(ZebraColor);
        var totalsBrush = new XSolidBrush(TotalsBackgroundColor);
        var whiteBrush = XBrushes.White;
        var borderPen = new XPen(BorderColor, 0.5);
        var orangePen = new XPen(AccentOrangeColor, 2.0);

        using var logoStream = TryOpenLogoStream();
        using var logoImage = logoStream is not null ? XImage.FromStream(logoStream) : null;

        PdfPage CreatePage(out XGraphics gfx, out double contentWidth, out double maxY)
        {
            var page = document.AddPage();
            page.Size = PageSize.A4;
            page.Orientation = landscape ? PageOrientation.Landscape : PageOrientation.Portrait;
            gfx = XGraphics.FromPdfPage(page);
            contentWidth = page.Width.Point - (margin * 2);
            maxY = page.Height.Point - margin - footerHeight;
            return page;
        }

        double DrawDocumentHeader(XGraphics gfx, double contentWidth, bool isContinuation)
        {
            var y = margin;

            if (logoImage is not null)
            {
                const double logoSize = 26;
                gfx.DrawImage(logoImage, margin, y, logoSize, logoSize);
                gfx.DrawString("FleetLink", brandFont, navyBrush, new XRect(margin + logoSize + 8, y + 3, 200, 22), XStringFormats.TopLeft);
            }
            else
            {
                gfx.DrawString("FleetLink", brandFont, navyBrush, new XRect(margin, y + 3, 200, 22), XStringFormats.TopLeft);
            }

            var generatedText = $"Generated: {metadata.GeneratedAt:yyyy-MM-dd HH:mm}";
            gfx.DrawString(generatedText, metaFont, mutedBrush, new XRect(margin, y + 8, contentWidth, 14), XStringFormats.TopRight);

            y += 32;
            var titleText = isContinuation ? $"{report.Title} (continued)" : report.Title;
            gfx.DrawString(titleText, titleFont, navyBrush, new XRect(margin, y, contentWidth, 18), XStringFormats.TopLeft);
            y += 20;

            var leftMeta = $"Branch: {metadata.BranchName}    |    Date Range: {metadata.DateRangeText}";
            var rightMeta = $"Generated by {metadata.GeneratedByName}, {metadata.GeneratedByRole}";
            gfx.DrawString(leftMeta, metaFont, mutedBrush, new XRect(margin, y, contentWidth * 0.58, 14), XStringFormats.TopLeft);
            gfx.DrawString(rightMeta, metaFont, mutedBrush, new XRect(margin + (contentWidth * 0.58), y, contentWidth * 0.42, 14), XStringFormats.TopRight);

            y += 16;
            gfx.DrawLine(orangePen, margin, y, margin + contentWidth, y);
            return y + 10;
        }

        var columnCount = report.Columns.Count;
        var rightAligned = BuildRightAlignedMask(report.Columns, report.Rows);

        CreatePage(out var gfx, out var contentWidth, out var maxY);
        var y = DrawDocumentHeader(gfx, contentWidth, isContinuation: false);

        if (report.Rows.Count == 0 || columnCount == 0)
        {
            var emptyBox = new XRect(margin, y + 12, contentWidth, 44);
            gfx.DrawRectangle(borderPen, zebraBrush, emptyBox);
            gfx.DrawString("No records for the selected filters", emptyFont, mutedBrush, emptyBox, XStringFormats.Center);
        }
        else
        {
            var columnWidths = ComputeColumnWidths(gfx, report.Columns, report.Rows, tableHeaderFont, cellFont, contentWidth);

            void DrawTableHeader(XGraphics g, ref double currentY)
            {
                gfx.DrawRectangle(navyBrush, margin, currentY, contentWidth, headerRowHeight);
                var x = margin;
                for (var c = 0; c < columnCount; c++)
                {
                    var align = rightAligned[c] ? XStringFormats.CenterRight : XStringFormats.CenterLeft;
                    var textRect = new XRect(x + 4, currentY, Math.Max(8, columnWidths[c] - 8), headerRowHeight);
                    var headerText = TruncateText(g, report.Columns[c], tableHeaderFont, textRect.Width);
                    g.DrawString(headerText, tableHeaderFont, whiteBrush, textRect, align);
                    x += columnWidths[c];
                }
                g.DrawLine(new XPen(AccentOrangeColor, 1.5), margin, currentY + headerRowHeight, margin + contentWidth, currentY + headerRowHeight);
                currentY += headerRowHeight;
            }

            void DrawDataRow(XGraphics g, IReadOnlyList<string> row, ref double currentY, bool isZebra, bool isTotals)
            {
                var bg = isTotals ? totalsBrush : isZebra ? zebraBrush : whiteBrush;
                var font = isTotals ? totalsFont : cellFont;
                g.DrawRectangle(borderPen, bg, margin, currentY, contentWidth, rowHeight);

                var x = margin;
                for (var c = 0; c < columnCount; c++)
                {
                    var raw = c < row.Count ? row[c] : string.Empty;
                    var align = rightAligned[c] ? XStringFormats.CenterRight : XStringFormats.CenterLeft;
                    var textRect = new XRect(x + 4, currentY, Math.Max(8, columnWidths[c] - 8), rowHeight);
                    var cellText = TruncateText(g, raw, font, textRect.Width);
                    g.DrawString(cellText, font, navyBrush, textRect, align);
                    x += columnWidths[c];
                }

                if (isTotals)
                {
                    g.DrawLine(new XPen(NavyColor, 1.0), margin, currentY, margin + contentWidth, currentY);
                }

                currentY += rowHeight;
            }

            DrawTableHeader(gfx, ref y);

            for (var r = 0; r < report.Rows.Count; r++)
            {
                if (y + rowHeight > maxY)
                {
                    gfx.Dispose();
                    CreatePage(out gfx, out contentWidth, out maxY);
                    y = DrawDocumentHeader(gfx, contentWidth, isContinuation: true);
                    DrawTableHeader(gfx, ref y);
                }

                DrawDataRow(gfx, report.Rows[r], ref y, isZebra: r % 2 == 1, isTotals: false);
            }

            var totalsRow = TryBuildTotalsRow(report);
            if (totalsRow is not null)
            {
                if (y + rowHeight > maxY)
                {
                    gfx.Dispose();
                    CreatePage(out gfx, out contentWidth, out maxY);
                    y = DrawDocumentHeader(gfx, contentWidth, isContinuation: true);
                    DrawTableHeader(gfx, ref y);
                }

                DrawDataRow(gfx, totalsRow, ref y, isZebra: false, isTotals: true);
            }
        }

        gfx.Dispose();

        // Draw "Page X of Y" footer on every page.
        var totalPages = document.Pages.Count;
        for (var i = 0; i < totalPages; i++)
        {
            var page = document.Pages[i];
            using var footerGfx = XGraphics.FromPdfPage(page, XGraphicsPdfPageOptions.Append);
            var footerY = page.Height.Point - margin - 14;
            var width = page.Width.Point - (margin * 2);
            footerGfx.DrawLine(borderPen, margin, footerY - 4, margin + width, footerY - 4);
            footerGfx.DrawString(report.Title, footerFont, mutedBrush, new XRect(margin, footerY, width * 0.6, 14), XStringFormats.TopLeft);
            footerGfx.DrawString($"Page {i + 1} of {totalPages}", footerFont, mutedBrush, new XRect(margin, footerY, width, 14), XStringFormats.TopRight);
        }

        document.Save(filePath);
    }

    public static string BuildDefaultFileName(string reportTitle, DateTime timestamp)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var cleanTitle = new string(reportTitle
            .Trim()
            .Select(ch => ch == ' ' ? '_' : invalid.Contains(ch) ? '_' : ch)
            .ToArray());

        while (cleanTitle.Contains("__", StringComparison.Ordinal))
        {
            cleanTitle = cleanTitle.Replace("__", "_", StringComparison.Ordinal);
        }

        return $"FleetLink_{cleanTitle.Trim('_')}_{timestamp:yyyyMMdd_HHmm}.pdf";
    }

    private static Stream? TryOpenLogoStream()
    {
        try
        {
            if (Application.Current is not null)
            {
                var info = Application.GetResourceStream(new Uri("pack://application:,,,/FleetLink;component/Assets/FleetLink_logo_transparent.png"));
                if (info?.Stream is not null)
                {
                    return info.Stream;
                }
            }
        }
        catch
        {
            // Fall back to disk lookup below when running outside WPF Application host.
        }

        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, "Design", "FleetLink_logo_transparent.png");
            if (File.Exists(candidate))
            {
                return File.OpenRead(candidate);
            }
            current = current.Parent;
        }

        return null;
    }

    private static bool[] BuildRightAlignedMask(IReadOnlyList<string> columns, IReadOnlyList<IReadOnlyList<string>> rows)
    {
        var mask = new bool[columns.Count];
        for (var c = 0; c < columns.Count; c++)
        {
            var header = columns[c];
            if (header.Equals("Trip ID", StringComparison.OrdinalIgnoreCase)
                || header.Contains("Cost", StringComparison.OrdinalIgnoreCase)
                || header.Contains("Odometer", StringComparison.OrdinalIgnoreCase)
                || header.Contains("Liters", StringComparison.OrdinalIgnoreCase)
                || header.Contains("Km/L", StringComparison.OrdinalIgnoreCase)
                || header.Contains("Distance", StringComparison.OrdinalIgnoreCase)
                || header.Contains("Capacity", StringComparison.OrdinalIgnoreCase)
                || header.Contains("Difference", StringComparison.OrdinalIgnoreCase)
                || header.Equals("Services", StringComparison.OrdinalIgnoreCase)
                || header.Equals("Entries", StringComparison.OrdinalIgnoreCase)
                || header.Equals("Fuel Logs", StringComparison.OrdinalIgnoreCase))
            {
                mask[c] = true;
                continue;
            }

            if (rows.Count > 0)
            {
                var sample = rows[0][c];
                if (sample.StartsWith('₱') || decimal.TryParse(sample, NumberStyles.Number, CultureInfo.InvariantCulture, out _))
                {
                    mask[c] = true;
                }
            }
        }
        return mask;
    }

    private static double[] ComputeColumnWidths(
        XGraphics gfx,
        IReadOnlyList<string> columns,
        IReadOnlyList<IReadOnlyList<string>> rows,
        XFont headerFont,
        XFont cellFont,
        double totalWidth)
    {
        var count = columns.Count;
        var desired = new double[count];
        for (var c = 0; c < count; c++)
        {
            var maxW = gfx.MeasureString(columns[c], headerFont).Width + 14;
            var sampleLimit = Math.Min(rows.Count, 50);
            for (var r = 0; r < sampleLimit; r++)
            {
                var val = c < rows[r].Count ? rows[r][c] : string.Empty;
                var w = gfx.MeasureString(val, cellFont).Width + 12;
                if (w > maxW) maxW = w;
            }
            desired[c] = Math.Clamp(maxW, 38, totalWidth * 0.35);
        }

        var sum = desired.Sum();
        if (sum <= 0)
        {
            return Enumerable.Repeat(totalWidth / count, count).ToArray();
        }

        var scale = totalWidth / sum;
        for (var c = 0; c < count; c++)
        {
            desired[c] *= scale;
        }
        return desired;
    }

    private static string TruncateText(XGraphics gfx, string text, XFont font, double maxWidth)
    {
        if (string.IsNullOrEmpty(text) || gfx.MeasureString(text, font).Width <= maxWidth)
        {
            return text;
        }

        const string ellipsis = "...";
        var len = text.Length;
        while (len > 1 && gfx.MeasureString(text[..len] + ellipsis, font).Width > maxWidth)
        {
            len--;
        }

        return len <= 1 ? ellipsis : text[..len] + ellipsis;
    }

    private static IReadOnlyList<string>? TryBuildTotalsRow(ReportResult report)
    {
        if (report.Rows.Count == 0 || report.Columns.Count == 0)
        {
            return null;
        }

        var summableColumns = new Dictionary<int, (decimal Sum, bool IsCurrency, bool IsInteger)>();
        for (var c = 0; c < report.Columns.Count; c++)
        {
            var header = report.Columns[c];
            var isTotalable = header is "Services" or "Entries" or "Fuel Logs" or "Liters" or "Total Liters" or "Total Cost" or "Cost";
            if (!isTotalable)
            {
                continue;
            }

            decimal sum = 0;
            var isCurrency = false;
            var isInteger = header is "Services" or "Entries" or "Fuel Logs";
            foreach (var row in report.Rows)
            {
                if (c >= row.Count) continue;
                var raw = row[c].Trim();
                if (string.IsNullOrEmpty(raw) || raw == "-") continue;
                if (raw.StartsWith('₱'))
                {
                    isCurrency = true;
                    raw = raw[1..].Trim();
                }

                if (decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed))
                {
                    sum += parsed;
                }
            }

            if (header is "Total Cost" or "Cost")
            {
                isCurrency = isCurrency || report.Title.Contains("Fuel", StringComparison.OrdinalIgnoreCase);
            }

            summableColumns[c] = (sum, isCurrency, isInteger);
        }

        if (summableColumns.Count == 0)
        {
            return null;
        }

        var totals = new string[report.Columns.Count];
        totals[0] = "Total";
        for (var c = 1; c < totals.Length; c++)
        {
            if (summableColumns.TryGetValue(c, out var total))
            {
                totals[c] = total.IsCurrency
                    ? $"₱{total.Sum.ToString("N2", CultureInfo.InvariantCulture)}"
                    : total.IsInteger
                        ? total.Sum.ToString("N0", CultureInfo.InvariantCulture)
                        : total.Sum.ToString("0.##", CultureInfo.InvariantCulture);
            }
            else
            {
                totals[c] = string.Empty;
            }
        }

        return totals;
    }

    public static void ExportWithDialog(Window owner, ReportResult report, string branchLabel, string dateRangeLabel)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(report);

        var now = DateTime.Now;
        var dialog = new SaveFileDialog
        {
            Filter = "PDF files (*.pdf)|*.pdf|All files (*.*)|*.*",
            DefaultExt = "pdf",
            AddExtension = true,
            FileName = BuildDefaultFileName(report.Title, now)
        };
        if (dialog.ShowDialog(owner) != true)
        {
            return;
        }

        try
        {
            var user = Session.CurrentUser;
            var metadata = new ReportPdfMetadata(
                branchLabel,
                dateRangeLabel,
                user?.FullName ?? "Unknown User",
                user is not null ? GetRoleDisplayName(user.Role) : "User",
                now);

            Export(report, metadata, dialog.FileName);

            var savedPath = dialog.FileName;
            ToastService.Success("Report saved", "Open", () => OpenSavedPdf(savedPath));
        }
        catch (IOException ex)
        {
            ExceptionHelper.Log(ex, "Report PDF Export");
            ToastService.Error("Could not save the PDF. If the file is open in another program, close it and try again.");
        }
        catch (UnauthorizedAccessException ex)
        {
            ExceptionHelper.Log(ex, "Report PDF Export");
            ToastService.Error("Could not save the PDF because the selected folder cannot be written to.");
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, "Report PDF Export");
            ToastService.Error("The PDF report could not be saved: " + ExceptionHelper.ToFriendlyMessage(ex));
        }
    }

    private static void OpenSavedPdf(string filePath)
    {
        try
        {
            Process.Start(new ProcessStartInfo(filePath) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ExceptionHelper.Log(ex, "Open Report PDF");
            ToastService.Error("The PDF was saved, but could not be opened automatically.");
        }
    }

    private static string GetRoleDisplayName(Role role) => role switch
    {
        Role.Administrator => "Administrator",
        Role.FleetManager => "Fleet Manager",
        Role.Dispatcher => "Dispatcher",
        Role.MaintenanceOfficer => "Maintenance Officer",
        Role.FuelFinanceClerk => "Fuel/Finance Clerk",
        _ => role.ToString()
    };

    private sealed class SegoeUiFontResolver : IFontResolver
    {
        private static readonly string FontsDir = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);

        public byte[]? GetFont(string faceName)
        {
            var fileName = faceName switch
            {
                "SegoeUI-Bold" => "segoeuib.ttf",
                _ => "segoeui.ttf"
            };
            var path = Path.Combine(FontsDir, fileName);
            return File.Exists(path) ? File.ReadAllBytes(path) : null;
        }

        public FontResolverInfo? ResolveTypeface(string familyName, bool isBold, bool isItalic)
        {
            return new FontResolverInfo(isBold ? "SegoeUI-Bold" : "SegoeUI-Regular");
        }
    }
}
