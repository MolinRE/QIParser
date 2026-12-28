using QIParser.Models;
using QIParser.Utils;
using System.Text;

const string TxtSubfolderName = "TXT";

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

Console.WriteLine(@"
QIParser, версия 1.5.0.
Автор: Константин Комаров (https://github.com/MolinRE/QIParser)
Описание: Конвертер файлов истории QIP и QIP Infium. Преобразует историю в TXT-файлы и/или HTML-страницу в кодировке UTF-8.
");

Console.WriteLine("Введите адрес папки, которая содержит файлы истории (*.AHF, *.BHD, *.QHF):");
var historyFolderPath = Console.ReadLine();

if (string.IsNullOrEmpty(historyFolderPath) || !Directory.Exists(historyFolderPath))
{
    Console.WriteLine("Указанная папка не существует.");
    return;
}

Console.Write("Искать файлы во вложенных папках? [Y/N]: ");
var searchOption = SearchOption.TopDirectoryOnly;
Console.WriteLine();

if (Console.ReadLine()?.ToLower() == "y")
{
    searchOption = SearchOption.AllDirectories;
}

var historyFiles = Directory.GetFiles(historyFolderPath, "*.?hf", searchOption);

if (historyFiles.Length == 0)
{
    Console.WriteLine("Файлов истории не найдено");
    return;
}

Console.WriteLine($"Найдено файлов: {historyFiles.Length}");
var userName = string.Empty;

do
{
    Console.Write("Введите ваш ник: ");
    userName = Console.ReadLine();
} while (string.IsNullOrEmpty(userName));

Console.WriteLine("Введите адрес папки, куда будут сохранены сконвертированные файлы истории:");
var outputFolderPath = Console.ReadLine();

if (string.IsNullOrEmpty(outputFolderPath) || !Directory.Exists(outputFolderPath))
{
    Console.WriteLine("Указанная папка не существует.");
    return;
}

var outputFormat = ReadOutputFormat();

outputFolderPath = Path.Combine(outputFolderPath.TrimEnd(Path.DirectorySeparatorChar), $"Конвертация {DateTime.Now:ddMMyyyy_HHmmss}");
Directory.CreateDirectory(outputFolderPath);

var chats = new List<HistoryChat>();
var messageCounts = new Dictionary<string, Dictionary<MessageKey, int>>();

foreach (var fileName in historyFiles)
{
    try
    {
        ReadFile(fileName, chats);
    }
    catch (Exception)
    {
        Console.WriteLine("Ошибка при конвертации файла:");
        Console.WriteLine(fileName);
    }
}

// Хронологический порядок сообщений объединённого чата.
foreach (var chat in chats)
{
    chat.Messages = chat.Messages.OrderBy(m => m.Time).ToList();
}

if (outputFormat is OutputFormat.Txt or OutputFormat.Both)
{
    // В режиме «Оба» TXT-файлы кладём в отдельную подпапку, чтобы не смешивать с HTML.
    var txtFolderPath = outputFormat == OutputFormat.Both
        ? Path.Combine(outputFolderPath, TxtSubfolderName)
        : outputFolderPath;

    Directory.CreateDirectory(txtFolderPath);

    foreach (var chat in chats.OrderBy(c => c.Nick).ThenBy(c => c.Uin))
    {
        WriteTxtFile(txtFolderPath, chat, userName);
    }
}

if (outputFormat is OutputFormat.Html or OutputFormat.Both && chats.Count > 0)
{
    new HtmlWriter().Write(outputFolderPath, chats, userName);
    Console.WriteLine(Path.Combine(outputFolderPath, HtmlWriter.HtmlFileName));
    Console.WriteLine(Path.Combine(outputFolderPath, HtmlWriter.DataFileName));
}

if (outputFormat is OutputFormat.Html && chats.Count == 0)
{
    Console.WriteLine("Не удалось прочитать ни одного файла истории, HTML не создан.");
}

OutputFormat ReadOutputFormat()
{
    while (true)
    {
        Console.WriteLine("Выберите формат вывода: [1] TXT, [2] HTML, [3] Оба (TXT + HTML):");
        var answer = Console.ReadLine()?.Trim().ToLower();

        switch (answer)
        {
            case "1" or "txt":
                return OutputFormat.Txt;
            case "2" or "html":
                return OutputFormat.Html;
            case "3" or "both" or "оба":
                return OutputFormat.Both;
            default:
                Console.WriteLine("Неизвестный вариант. Введите 1, 2 или 3.");
                break;
        }
    }
}

// Читает файл истории и добавляет его сообщения в чат контакта (группировка по UIN).
// Сообщения, совпадающие по (IsMy, Time, Text), не дублируются, если файлы пересекаются по периоду.
void ReadFile(string fileName, List<HistoryChat> chats)
{
    using var reader = new QHFReader(fileName);

    var uin = NormalizeUin(reader.Uin);
    var chat = chats.FirstOrDefault(c => c.Uin == uin);
    if (chat is null)
    {
        chat = new HistoryChat
        {
            Nick = reader.Nick,
            Uin = uin,
            SourceUin = reader.Uin
        };
        chats.Add(chat);
    }

    if (!string.IsNullOrEmpty(reader.Nick) && !chat.Nicks.Contains(reader.Nick))
    {
        chat.Nicks.Add(reader.Nick);
    }

    chat.Size += reader.Size;

    var fileMessages = new List<HistoryMessage>();
    var msg = new QHFMessage();

    while (reader.GetNextMessage(msg))
    {
        fileMessages.Add(new HistoryMessage
        {
            IsMy = msg.IsMy,
            Time = msg.Time,
            Text = msg.Text
        });
    }

    // В одном файле одинаковые сообщения (то же время, текст и направление) допустимы —
    // учитываем их количество: берём максимум из файла и уже накопленного в чате,
    // чтобы пересекающиеся периоды не задваивали сообщения, но и не теряли повторы.
    if (!messageCounts.TryGetValue(uin, out var chatCounts))
    {
        chatCounts = new Dictionary<MessageKey, int>();
        messageCounts[uin] = chatCounts;
    }

    var fileCounts = new Dictionary<MessageKey, int>();
    var seen = new Dictionary<MessageKey, int>();
    var toAdd = new List<HistoryMessage>();

    foreach (var m in fileMessages)
    {
        var key = new MessageKey(m.IsMy, m.Time, m.Text);
        seen.TryGetValue(key, out var index);
        seen[key] = ++index;

        fileCounts.TryGetValue(key, out var total);
        fileCounts[key] = total + 1;

        chatCounts.TryGetValue(key, out var kept);

        if (index > kept)
        {
            toAdd.Add(m);
        }
    }

    foreach (var pair in fileCounts)
    {
        chatCounts.TryGetValue(pair.Key, out var kept);
        chatCounts[pair.Key] = Math.Max(kept, pair.Value);
    }

    chat.Messages.AddRange(toAdd);
}

void WriteTxtFile(string outputFolderPath, HistoryChat chat, string userName)
{
    var fileNameWithoutExtension = CleanFileName(chat.Nick);
    var outputFileName = Path.Combine(outputFolderPath, $"{fileNameWithoutExtension}.txt");

    if (File.Exists(outputFileName))
    {
        var count = Directory.GetFiles(outputFolderPath, $"{fileNameWithoutExtension}_*.txt").Length;
        fileNameWithoutExtension = fileNameWithoutExtension + "_" + (count + 1);
        outputFileName = Path.Combine(outputFolderPath, $"{fileNameWithoutExtension}.txt");
    }

    using var fs = new FileStream(outputFileName, FileMode.Create);
    using var sw = new StreamWriter(fs, Encoding.UTF8);

    HistoryWriter.WriteHeader(sw.WriteLine, chat);

    foreach (var message in chat.Messages)
    {
        HistoryWriter.WriteBody(sw.WriteLine, message, userName, chat.Nick);
    }

    Console.WriteLine(outputFileName);
}

// UIN может быть в формате «406683637@qip.ru» — это особенность хранения истории.
// После чтения файла UIN нормализуется до цифр и дальше используется только он;
// исходное значение сохраняется отдельно (HistoryChat.SourceUin) для отображения.
string NormalizeUin(string uin)
{
    var value = (uin ?? string.Empty).Trim();
    var atIndex = value.IndexOf('@');
    return atIndex >= 0 ? value[..atIndex] : value;
}

string CleanFileName(string readerNick)
{
    var sb = new StringBuilder();

    foreach (var ch in readerNick)
    {
        sb.Append(Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch);
    }

    return sb.ToString();
}

enum OutputFormat
{
    Txt,
    Html,
    Both
}

record struct MessageKey(bool IsMy, DateTime Time, string Text);
