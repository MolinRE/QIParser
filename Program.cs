using QIParser.Models;
using QIParser.Utils;
using System.Text;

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

foreach (var fileName in historyFiles)
{
    try
    {
        ConvertFile(fileName, outputFolderPath, userName, chats);
    }
    catch (Exception)
    {
        Console.WriteLine("Ошибка при конвертации файла:");
        Console.WriteLine(fileName);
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

void ConvertFile(string fileName, string outputFolderPath, string userName, List<HistoryChat> chats)
{
    using var reader = new QHFReader(fileName);

    var chat = new HistoryChat
    {
        Nick = reader.Nick,
        Uin = reader.Uin
    };

    var msg = new QHFMessage();

    while (reader.GetNextMessage(msg))
    {
        chat.Messages.Add(new HistoryMessage
        {
            IsMy = msg.IsMy,
            Time = msg.Time,
            Text = msg.Text
        });
    }

    chats.Add(chat);

    if (outputFormat is OutputFormat.Txt or OutputFormat.Both)
    {
        WriteTxtFile(outputFolderPath, reader, chat, userName);
    }
}

void WriteTxtFile(string outputFolderPath, QHFReader reader, HistoryChat chat, string userName)
{
    var fileNameWithoutExtension = CleanFileName(reader.Nick);
    var outputFileName = Path.Combine(outputFolderPath, $"{fileNameWithoutExtension}.txt");

    if (File.Exists(outputFileName))
    {
        var count = Directory.GetFiles(outputFolderPath, $"{fileNameWithoutExtension}_*.txt").Length;
        fileNameWithoutExtension = fileNameWithoutExtension + "_" + (count + 1);
        outputFileName = Path.Combine(outputFolderPath, $"{fileNameWithoutExtension}.txt");
    }

    using var fs = new FileStream(outputFileName, FileMode.Create);
    using var sw = new StreamWriter(fs, Encoding.UTF8);

    HistoryWriter.WriteHeader(sw.WriteLine, reader);

    foreach (var message in chat.Messages)
    {
        HistoryWriter.WriteBody(sw.WriteLine, new QHFMessage
        {
            IsMy = message.IsMy,
            Time = message.Time,
            Text = message.Text
        }, userName, reader.Nick);
    }

    Console.WriteLine(outputFileName);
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
