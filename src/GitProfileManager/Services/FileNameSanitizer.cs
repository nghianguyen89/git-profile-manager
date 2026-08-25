namespace GitProfileManager.Services;

public static class FileNameSanitizer
{
    public static string ToSafeFileName(string value)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var chars = value.Trim().Select(ch => invalid.Contains(ch) ? '-' : ch).ToArray();
        var result = new string(chars);
        while (result.Contains("--", StringComparison.Ordinal))
        {
            result = result.Replace("--", "-", StringComparison.Ordinal);
        }

        return string.IsNullOrWhiteSpace(result) ? "profile" : result;
    }
}
