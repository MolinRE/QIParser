using QIParser.Models;
using QIParser.Utils;
using System.Diagnostics;
using System.Text;

public class QHFReader : IDisposable
{
    private const string Sign = "QHF";
    private static readonly Encoding Encoding = Encoding.UTF8;

    /// <summary>
    /// Длина подписи файла ("QHF").
    /// </summary>
    private const int FileSignLength = 3;

    /// <summary>
    /// Непонятные (зарезервированные) участки заголовка, которые пропускаются при чтении.
    /// </summary>
    private const int HeaderUnknownLength1 = 10;
    private const int HeaderUnknownLength2 = 16;

    /// <summary>
    /// Подпись записи сообщения (поле Signature).
    /// </summary>
    private const short RecordSignature = 1;

    /// <summary>
    /// Начало записи сообщения не входит в значение BlockSize:
    /// Signature (Int16, 2 байта) + BlockSize (Int32, 4 байта).
    /// </summary>
    private const int RecordSizePrefixLength = sizeof(short) + sizeof(int); // 6

    /// <summary>
    /// Поля записи между BlockSize и полем длины текста:
    /// id (тип 2 + размер 2 + значение 4), дата (2 + 2 + 4),
    /// признак направления (2 + 2 + 1), тег длины текста (2 + 2) = 25 байт.
    /// </summary>
    private const int RecordFieldsLength = 8 + 8 + 5 + 4; // 25

    /// <summary>
    /// Длина заголовка записи до поля длины текста: Signature + BlockSize + поля.
    /// </summary>
    private const int RecordHeaderLength = RecordSizePrefixLength + RecordFieldsLength; // 31

    /// <summary>
    /// Длина поля «размер текста»: Int32 в QipInfiumOrHigher, UInt16 в старых версиях.
    /// </summary>
    private const int TextSizeFieldLength = sizeof(int); // 4
    private const int TextSizeFieldLengthLegacy = sizeof(ushort); // 2
    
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

        var sign = string.Concat(br.ReadChars(FileSignLength));
        if (sign != Sign)
        {
            Console.WriteLine($"Подпись не совпадает! Ожидаемая {Sign}, реальная {sign}");
        }
        Version = (QHFVersion) br.ReadByte();
        Debug.WriteLine($"Версия файла истории: {Version.ToString()}");
        
        Size = br.ReadInt32();
        // Неизвестно
        br.ReadBytes(HeaderUnknownLength1);
        // Неизвестно
        br.ReadBytes(HeaderUnknownLength2);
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
        // Тип поля (всегда 0x0f или 0x06)
        br.ReadInt16();
        // Размер поля (всегда 4)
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
        var check = msgSize + diff - RecordSizePrefixLength;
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

            if (start + RecordSizePrefixLength > fs.Length)
            {
                // хвост короче заголовка записи — это не сообщение
                fs.Position = fs.Length;
                return false;
            }

            // Удалённые/повреждённые записи и выравнивание в конце файла заполнены нулями.
            if (IsZeroRecord(start))
            {
                if (!TryResync(start + RecordSizePrefixLength))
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

            // В начале некоторых файлов QIP пишет пустую запись-заглушку:
            // id=1, дата 0 (01.01.1970 00:00:00), текст пустой.
            // Это не сообщение — пропускаем.
            if (IsEmptyPlaceholderRecord(msg))
            {
                continue;
            }

            return true;
        }

        return false;
    }

    /// <summary>
    /// Пустая запись-заглушка в начале файла: нулевая дата (01.01.1970 00:00:00) и пустой текст.
    /// Сообщением не является, в историю попадать не должна.
    /// </summary>
    private static bool IsEmptyPlaceholderRecord(QHFMessage msg)
    {
        return msg.Time == DateTimeHelper.UnixStart && string.IsNullOrEmpty(msg.Text);
    }

    /// <summary>
    /// Длина заголовка записи сообщения до начала текста: фиксированные поля + поле длины текста.
    /// </summary>
    private int MessageHeaderLength => RecordHeaderLength + (Version == QHFVersion.QipInfiumOrHigher ? TextSizeFieldLength : TextSizeFieldLengthLegacy);

    /// <summary>
    /// Начало записи заполнено нулями (подпись и размер блока равны нулю).
    /// </summary>
    private bool IsZeroRecord(long pos)
    {
        if (pos + RecordSizePrefixLength > fs.Length)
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
        if (br.ReadInt16() != RecordSignature)
        {
            return false;
        }

        var blockSize = br.ReadInt32();
        if (blockSize < 0)
        {
            return false;
        }

        fs.Position = pos + RecordHeaderLength;
        var msgSize = Version == QHFVersion.QipInfiumOrHigher ? br.ReadInt32() : br.ReadUInt16();
        if (msgSize < 0)
        {
            return false;
        }

        var check = msgSize + MessageHeaderLength - RecordSizePrefixLength;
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
        for (var pos = from; pos + sizeof(short) <= fs.Length; pos++)
        {
            fs.Position = pos;
            if (br.ReadInt16() != RecordSignature)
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
