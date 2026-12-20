using System.Globalization;
using System.Text;

namespace ParkMitra_BE.Helpers;

public static class CsvWriter
{
    private static string Cell(string? v)
    {
        var s = v ?? string.Empty;
        if (s.Length > 0 && "=+-@\t\r".Contains(s[0])) s = "'" + s;
        if (s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0) s = "\"" + s.Replace("\"", "\"\"") + "\"";
        return s;
    }

    public static string Row(params object?[] cells) => string.Join(",", cells.Select(c => c switch
    {
        null => string.Empty,
        decimal d => d.ToString("0.00", CultureInfo.InvariantCulture),
        int n => n.ToString(CultureInfo.InvariantCulture),
        _ => Cell(c.ToString())
    }));


    public static byte[] ToBytes(IEnumerable<string> rows)
    {
        var enc = new UTF8Encoding(true);
        return enc.GetPreamble().Concat(enc.GetBytes(string.Join("\r\n", rows) + "\r\n")).ToArray();
    }
}