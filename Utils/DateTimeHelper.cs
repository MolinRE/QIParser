namespace QIParser.Utils;

public static class DateTimeHelper
{
    /// <summary>
    /// Начало эпохи Unix (01.01.1970 00:00:00) — соответствует нулевой дате в файле истории.
    /// </summary>
    public static DateTime UnixStart { get; } = new(1970, 1, 1);
    
    public static DateTime UnixTimeStampToDateTime(int unixTimeStamp)
    {
        return UnixStart.AddSeconds(unixTimeStamp);
    }
}
