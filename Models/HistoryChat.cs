namespace QIParser.Models;

/// <summary>
/// Чат контакта (все файлы истории с одним UIN объединены).
/// </summary>
public class HistoryChat
{
    /// <summary>
    /// Основной ник контакта (первый встретившийся) — для отображения и имени файла.
    /// </summary>
    public string Nick { get; set; } = string.Empty;

    /// <summary>
    /// Все ники, встречающиеся у контакта в файлах истории (без повторов).
    /// </summary>
    public List<string> Nicks { get; set; } = [];

    /// <summary>
    /// Обработанный UIN контакта (только цифры) — используется для группировки и сравнения.
    /// </summary>
    public string Uin { get; set; } = string.Empty;

    /// <summary>
    /// Исходный UIN в том виде, как он записан в файле истории (например, «406683637@qip.ru») — для отображения.
    /// </summary>
    public string SourceUin { get; set; } = string.Empty;

    /// <summary>
    /// Суммарный размер исходных файлов истории в байтах.
    /// </summary>
    public long Size { get; set; }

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
