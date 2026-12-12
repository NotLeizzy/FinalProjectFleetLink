using System.Globalization;
using System.Text.RegularExpressions;
using FinalProjectFleetLink.Data;
using FinalProjectFleetLink.Helpers;
using Microsoft.EntityFrameworkCore;

namespace FinalProjectFleetLink.Services;

public sealed class ReferenceNumberGenerator
{
    private static readonly Regex LegacyReferencePattern = new(
        "^SH-(?<date>\\d{8})-(?<counter>\\d{4})$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex DeviceReferencePattern = new(
        "^SH-(?<date>\\d{8})-(?<device>[A-Z0-9]{4,8})-(?<counter>\\d{4})$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public async Task<string> GenerateAsync(DateTime? now = null, string? deviceTag = null)
    {
        var current = now ?? DateTime.Now;
        await using var db = DbContextFactory.Create();
        return await GenerateAsync(db, current, deviceTag);
    }

    public Task<string> GenerateAsync(FleetLinkDbContext db, DateTime now)
        => GenerateAsync(db, now, null);

    public async Task<string> GenerateAsync(FleetLinkDbContext db, DateTime now, string? deviceTag)
    {
        ArgumentNullException.ThrowIfNull(db);
        var dateText = now.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        var tag = NormalizeDeviceTag(deviceTag ?? DeviceIdentity.GetDeviceTag());
        var prefix = $"SH-{dateText}-{tag}-";
        var existingReferences = await db.Shipments
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(shipment => shipment.ReferenceNo.StartsWith(prefix))
            .Select(shipment => shipment.ReferenceNo)
            .ToListAsync();
        var highestCounter = existingReferences
            .Select(reference => ParseCounter(reference, dateText, tag))
            .DefaultIfEmpty()
            .Max();
        return Format(dateText, tag, highestCounter + 1);
    }

    public async Task<bool> IsUniqueAsync(string referenceNo, int? excludedShipmentId = null)
    {
        if (string.IsNullOrWhiteSpace(referenceNo))
        {
            return false;
        }

        await using var db = DbContextFactory.Create();
        return !await db.Shipments
            .IgnoreQueryFilters()
            .AnyAsync(shipment =>
                shipment.ReferenceNo == referenceNo.Trim()
                && (!excludedShipmentId.HasValue || shipment.ShipmentId != excludedShipmentId.Value));
    }

    public static bool IsValidFormat(string referenceNo)
    {
        if (string.IsNullOrWhiteSpace(referenceNo))
        {
            return false;
        }

        var normalized = referenceNo.Trim().ToUpperInvariant();
        return DeviceReferencePattern.IsMatch(normalized) || LegacyReferencePattern.IsMatch(normalized);
    }

    public static string Normalize(string referenceNo)
    {
        var normalized = referenceNo.Trim().ToUpperInvariant();
        if (!IsValidFormat(normalized))
        {
            throw new ArgumentException("Reference number must use the format SH-yyyyMMdd-XXXXXX-0001 or SH-yyyyMMdd-0001.");
        }
        return normalized;
    }

    private static string NormalizeDeviceTag(string rawTag)
    {
        var cleaned = new string((rawTag ?? string.Empty)
            .Trim()
            .ToUpperInvariant()
            .Where(char.IsLetterOrDigit)
            .Take(8)
            .ToArray());
        if (cleaned.Length < 4)
        {
            throw new ArgumentException("Device tag must contain at least 4 alphanumeric characters.", nameof(rawTag));
        }
        return cleaned;
    }

    private static int ParseCounter(string reference, string dateText, string deviceTag)
    {
        var match = DeviceReferencePattern.Match(reference);
        if (!match.Success
            || match.Groups["date"].Value != dateText
            || !string.Equals(match.Groups["device"].Value, deviceTag, StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }
        return int.TryParse(match.Groups["counter"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var counter)
            ? counter
            : 0;
    }

    private static string Format(string dateText, string deviceTag, int counter)
    {
        if (counter > 9999)
        {
            throw new InvalidOperationException("The daily shipment reference counter is exhausted.");
        }
        return $"SH-{dateText}-{deviceTag}-{counter:0000}";
    }
}
