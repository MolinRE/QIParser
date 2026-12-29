using QIParser.Models;
using QIParser.Utils;
using System.Diagnostics;
using System.Text;

public class QHFReader : IDisposable
{
    private const string Sign = "QHF";
    private static readonly Encoding Encoding = Encoding.UTF8;
    
    private readonly BinaryReaderBE br;
    private readonly FileStream fs;
    public string Nick { get; }

    public string Uin { get; }

    public int MsgCount { get; }

    /// <summary>
    /// Последний (максимальный) ID сообщения в файле. Может быть больше <see cref="MsgCount"/>,
    /// если часть сообщений была удалена.
    /// </summary>
    public int LastMessageId { get; }

    public int Size { get; }

    public QHFVersion Version { get; }

    public QHFReader(string path)
    {
        fs = new FileStream(path, FileMode.Open);
        br = new BinaryReaderBE(fs, Encoding);
        
        // Заголовок
        Debug.WriteLine("Чтение заголовка");

        var sign = string.Concat(br.ReadChars(3));
        if (sign != Sign)
        {
            Console.WriteLine($"Подпись не совпадает! Ожидаемая {Sign}, реальная {sign}");
        }
        Version = (QHFVersion) br.ReadByte();
        Debug.WriteLine($"Версия файла истории: {Version.ToString()}");
        
        Size = br.ReadInt32();
        // Неизвестно
        br.ReadBytes(10);
        // Неизвестно
        br.ReadBytes(16);
        // Количество сообщений
        MsgCount = br.ReadInt32();
        // Последний ID сообщения (счётчик ID), не количество: у удалённых сообщений ID
        // может остаться пропущенным, поэтому это поле может быть больше MsgCount.
        LastMessageId = br.ReadInt32();

        // Зарезервировано
        br.ReadInt16();
        
        Debug.WriteLine("Заголовок ОК");
        
        // Блок данных UIN и Nickname
        var uinLength = br.ReadInt16();
        Uin = Encoding.GetString(br.ReadBytes(uinLength));
        var nickLength = br.ReadInt16();
        Nick = Encoding.GetString(br.ReadBytes(nickLength));
    }
    
    private void ReadMessage(QHFMessage msg, QHFVersion version)
    {
        var start = fs.Position;

        msg.Signature = br.ReadInt16();
        var blockSize = br.ReadInt32();

        // Тип поля с id сообщения - Всегда 1
        br.ReadInt16();
        // Размер поля - всегда 4
        br.ReadInt16();
        // Номер сообщения
        msg.ID = br.ReadInt32();
        // Тип поля с датой сообщения - всегда 2
        br.ReadInt16();
        // Размер поля -- всегда 4
        br.ReadInt16();
        // Дата и время отправки в Unix time
        var time = br.ReadInt32();
        msg.Time = DateTimeHelper.UnixTimeStampToDateTime(time);

        // Тип поля с ?? - всегда 3
        br.ReadInt16();
        // Само ?? -- всегда 3
        br.ReadInt16();
        // Входящее или исходящее
        msg.IsMy = br.ReadBoolean();
        // Тип поля = 0x0f
        br.ReadInt16();
        // Размер поля = 0x04  
        br.ReadInt16();
        // Размер самого сообщения

        var msgSize = version == QHFVersion.QipInfiumOrHigher ? br.ReadInt32() : br.ReadUInt16();
        var end = fs.Position;
        var text = br.ReadBytes(msgSize);

        DecodeBytes(text);

        // Почему-то требуется дополнительная кодировка
        if (version == QHFVersion.Unknown)
        {
            DecodeBytes(text);
        }

        msg.Text = Encoding.GetString(text);

        var diff = end - start;

        // Почему 6 -- неизвестно
        var check = msgSize + diff - 6;
        if (check != blockSize)
        {
            Console.WriteLine($"Размер блока не совпадает (ожидал {blockSize}, получил {check})");
        }
    }

    public bool GetNextMessage(QHFMessage msg)
    {
        while (fs.Position < fs.Length)
        {
            var start = fs.Position;

            if (start + 6 > fs.Length)
            {
                // хвост короче заголовка записи — это не сообщение
                fs.Position = fs.Length;
                return false;
            }

            // Удалённые/повреждённые записи и выравнивание в конце файла заполнены нулями.
            if (IsZeroRecord(start))
            {
                if (!TryResync(start + 6))
                {
                    return false;
                }

                continue;
            }

            if (!IsValidRecord(start))
            {
                Console.WriteLine($"Повреждённая запись сообщения (позиция {start}), поиск следующей...");
                if (!TryResync(start + 1))
                {
                    return false;
                }

                continue;
            }

            fs.Position = start;
            ReadMessage(msg, Version);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Длина заголовка записи сообщения до начала текста: фиксированные поля + поле длины текста.
    /// </summary>
    private int MessageHeaderLength => 31 + (Version == QHFVersion.QipInfiumOrHigher ? 4 : 2);

    /// <summary>
    /// Начало записи заполнено нулями (подпись и размер блока равны нулю).
    /// </summary>
    private bool IsZeroRecord(long pos)
    {
        if (pos + 6 > fs.Length)
        {
            return false;
        }

        fs.Position = pos;
        return br.ReadInt16() == 0 && br.ReadInt32() == 0;
    }

    /// <summary>
    /// Проверяет, что по позиции начинается корректная запись сообщения:
    /// подпись равна 1, размер блока совпадает с фактическим, текст не выходит за пределы файла.
    /// </summary>
    private bool IsValidRecord(long pos)
    {
        if (pos + MessageHeaderLength > fs.Length)
        {
            return false;
        }

        fs.Position = pos;
        if (br.ReadInt16() != 1)
        {
            return false;
        }

        var blockSize = br.ReadInt32();
        if (blockSize < 0)
        {
            return false;
        }

        fs.Position = pos + 31;
        var msgSize = Version == QHFVersion.QipInfiumOrHigher ? br.ReadInt32() : br.ReadUInt16();
        if (msgSize < 0)
        {
            return false;
        }

        var check = msgSize + MessageHeaderLength - 6;
        if (check != blockSize)
        {
            return false;
        }

        return pos + MessageHeaderLength + msgSize <= fs.Length;
    }

    /// <summary>
    /// Ищет следующую корректную запись сообщения начиная с указанной позиции.
    /// Если не найдена — считает, что файл закончился.
    /// </summary>
    private bool TryResync(long from)
    {
        for (var pos = from; pos + 2 <= fs.Length; pos++)
        {
            fs.Position = pos;
            if (br.ReadInt16() != 1)
            {
                continue;
            }

            if (IsValidRecord(pos))
            {
                fs.Position = pos;
                return true;
            }
        }

        fs.Position = fs.Length;
        return false;
    }

    private void DecodeBytes(byte[] array)
    {
        for (var i = 0; i < array.Length; i++)
        {
            array[i] = (byte) (byte.MaxValue - array[i] - i - 1);
        }
    }

    public void Dispose()
    {
        br.Close();
        fs.Close();
    }
}
