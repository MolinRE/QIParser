namespace QIParser.Models;

/// <summary>
/// Чат для HTML-представления истории.
/// </summary>
public class HistoryChat
{
    public string Nick { get; set; } = string.Empty;

    public string Uin { get; set; } = string.Empty;

    public List<HistoryMessage> Messages { get; set; } = [];
}

/// <summary>
/// Сообщение чата для HTML-представления истории.
/// </summary>
public class HistoryMessage
{
    public bool IsMy { get; set; }

    public DateTime Time { get; set; }

    public string Text { get; set; } = string.Empty;
}
