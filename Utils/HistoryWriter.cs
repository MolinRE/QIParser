using QIParser.Models;

namespace QIParser.Utils;

public class HistoryWriter
{
    public static void WriteHeader(Action<string> writer, HistoryChat chat)
    {
        writer.Invoke($"History size: {SizeTextRepresentation(chat.Size)} ({chat.Size} bytes)");
        writer.Invoke($"Message count: {chat.Messages.Count}");
        writer.Invoke($"UIN: {chat.Uin}");
        writer.Invoke($"Nickname: {string.Join(", ", chat.Nicks)}");
        writer.Invoke("---------------------------------------------------");
    }

    public static void WriteBody(Action<string> writer, HistoryMessage msg, string myNick, string contactNick)
    {
        var sender = msg.IsMy ? myNick : contactNick;
        writer.Invoke($"{sender} [{msg.Time:dd.MM.yyyy HH:mm:ss}]");
        writer.Invoke(msg.Text);
        writer.Invoke("");
    }

    public static string SizeTextRepresentation(long size)
    {
        var bytes = "bytes";
        double fullSize = size;

        if (fullSize > 1024)
        {
            fullSize = fullSize / 1024;

            if (fullSize < 1024)
            {
                bytes = "kb";
            }
            else
            {
                fullSize = fullSize / 1024;

                if (fullSize < 1024)
                {
                    bytes = "mb";
                }
                else
                {
                    fullSize = fullSize / 1024;

                    if (fullSize < 1024) bytes = "gb";
                }
            }
        }

        return $"{fullSize:00.##} {bytes}";
    }
}
