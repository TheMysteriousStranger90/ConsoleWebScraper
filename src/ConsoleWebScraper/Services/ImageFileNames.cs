using System.Collections.Frozen;
using System.Globalization;
using System.Text;

namespace ConsoleWebScraper.Services;

/// <summary>
/// Chooses file names for images. Addresses come from the page and are untrusted: a name never holds
/// a path, and is valid on Windows and Linux alike.
/// </summary>
internal static class ImageFileNames
{
    // Leaves room for a suffix and an extension within the 255 bytes most file systems allow.
    private const int MaxNameBytes = 200;

    private static readonly FrozenDictionary<string, string> _extensionsByMediaType = new Dictionary<string, string>
    {
        ["image/apng"] = ".apng",
        ["image/avif"] = ".avif",
        ["image/bmp"] = ".bmp",
        ["image/gif"] = ".gif",
        ["image/jpeg"] = ".jpg",
        ["image/jpg"] = ".jpg",
        ["image/png"] = ".png",
        ["image/svg+xml"] = ".svg",
        ["image/tiff"] = ".tiff",
        ["image/vnd.microsoft.icon"] = ".ico",
        ["image/webp"] = ".webp",
        ["image/x-icon"] = ".ico"
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenSet<string> _imageExtensions =
        FrozenSet.Create(StringComparer.OrdinalIgnoreCase, [.. _extensionsByMediaType.Values, ".jpeg", ".jfif", ".tif"]);

    private static readonly FrozenSet<string> _reservedNames = FrozenSet.Create(
        StringComparer.OrdinalIgnoreCase,
        [
            "CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$",
            .. "0123456789¹²³".SelectMany(digit => new[] { $"COM{digit}", $"LPT{digit}" })
        ]);

    /// <summary>Names depend only on the order of the images, not on which download finishes first.</summary>
    public static IReadOnlyList<ImageFile> Assign(IEnumerable<Uri> images)
    {
        // Windows ignores case, so "Logo" and "logo" are the same name.
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return [.. images.Select(image => Assign(image, taken))];
    }

    public static string ExtensionFor(string? mediaType) =>
        mediaType is not null && _extensionsByMediaType.TryGetValue(mediaType, out var extension) ? extension : ".bin";

    private static ImageFile Assign(Uri image, HashSet<string> taken)
    {
        // An escaped slash is still a slash once decoded, so split after decoding.
        var segment = Uri.UnescapeDataString(image.AbsolutePath).Split('/', '\\')[^1];
        var extension = Path.GetExtension(segment);
        var isImageExtension = _imageExtensions.Contains(extension);
        var name = MakeSafe(isImageExtension ? segment[..^extension.Length] : segment);

        var unique = name;
        for (var number = 2; !taken.Add(unique); number++)
        {
            unique = $"{name}-{number}";
        }

        return new ImageFile(image, unique, isImageExtension ? extension : null);
    }

    private static string MakeSafe(string name)
    {
        var safe = new StringBuilder(name.Length);
        var bytes = 0;
        foreach (var rune in name.EnumerateRunes())
        {
            var next = IsAllowed(rune) ? rune : new Rune('_');
            bytes += next.Utf8SequenceLength;
            if (bytes > MaxNameBytes)
            {
                break;
            }

            safe.Append(next);
        }

        // Windows drops trailing dots and spaces; a leading dot hides the file on Linux.
        var trimmed = safe.ToString().Trim(' ', '.');
        if (trimmed.Length == 0)
        {
            return "image";
        }

        // Windows treats "CON.anything" as the console device.
        return _reservedNames.Contains(trimmed.Split('.')[0].TrimEnd()) ? $"_{trimmed}" : trimmed;
    }

    // Format characters include the right-to-left override, which can disguise a name.
    private static bool IsAllowed(Rune rune) =>
        rune != Rune.ReplacementChar
        && Rune.GetUnicodeCategory(rune) is not (UnicodeCategory.Control or UnicodeCategory.Format)
        && !(rune.IsAscii && "<>:\"/\\|?*".Contains((char)rune.Value));
}
