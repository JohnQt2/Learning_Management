namespace LMS.CoreApplicationServices.Common;

/// <summary>Một ô CSV mở an toàn bằng Excel: ô bắt đầu bằng = + - @ được thêm dấu nháy đơn để không chạy như công thức.</summary>
public static class CsvCell
{
    public static string Quote(string? value)
    {
        var text = value ?? "";
        if (text.Length > 0 && text[0] is '=' or '+' or '-' or '@' or '\t' or '\r') text = "'" + text;
        return "\"" + text.Replace("\"", "\"\"") + "\"";
    }
}
