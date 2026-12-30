using QIParser.Models;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;

namespace QIParser.Utils;

/// <summary>
/// Формирует HTML-представление истории всех чатов: страницу интерфейса (index.html)
/// и отдельный файл данных (data.js), подключаемый через &lt;script src&gt;, чтобы
/// страница открывалась по file:// без сервера.
/// </summary>
public class HtmlWriter
{
    public const string HtmlFileName = "index.html";
    public const string DataFileName = "data.js";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
        WriteIndented = false
    };

    public void Write(string outputFolderPath, IReadOnlyList<HistoryChat> chats, string myNick)
    {
        var payload = new
        {
            MyNick = myNick,
            Chats = chats
        };

        var json = JsonSerializer.Serialize(payload, JsonOptions);
        // '<' в JSON бывает только внутри строк: экранируем, чтобы '</script>' или '<!--'
        // в тексте сообщения не сломали разметку.
        json = json.Replace("<", "\\u003c");

        var encoding = new UTF8Encoding(false);

        File.WriteAllText(Path.Combine(outputFolderPath, HtmlFileName), Template, encoding);
        File.WriteAllText(Path.Combine(outputFolderPath, DataFileName), $"window.QIP_DATA = {json};", encoding);
    }

    private const string Template =
        """
        <!DOCTYPE html>
        <html lang="ru">
        <head>
        <meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <title>История чатов QIP</title>
        <style>
          * { box-sizing: border-box; }
          html, body { height: 100%; margin: 0; }
          body {
            display: flex;
            font-family: -apple-system, "Segoe UI", Roboto, Arial, sans-serif;
            font-size: 14px;
            color: #222;
            background: #f2f3f5;
          }
          #sidebar {
            width: 320px;
            min-width: 220px;
            display: flex;
            flex-direction: column;
            background: #fff;
            border-right: 1px solid #d8dade;
          }
          #sort-bar {
            display: flex;
            align-items: center;
            gap: 6px;
            padding: 8px;
            border-bottom: 1px solid #d8dade;
            background: #fafafa;
            font-size: 12px;
            color: #555;
          }
          #sort-bar label {
            white-space: nowrap;
          }
          #sort-select {
            flex: 1;
            min-width: 0;
            padding: 4px 6px;
            font-size: 12px;
            border: 1px solid #c9ccd1;
            border-radius: 4px;
            background: #fff;
            color: #333;
          }
          #sort-direction, #sort-help-button {
            border: 1px solid #c9ccd1;
            background: #fff;
            border-radius: 4px;
            padding: 4px 8px;
            font-size: 12px;
            cursor: pointer;
            color: #333;
            min-width: 32px;
          }
          #sort-help {
            padding: 8px;
            border-bottom: 1px solid #d8dade;
            background: #fffbe6;
            font-size: 12px;
            color: #555;
            line-height: 1.4;
          }
          #sort-help[hidden] { display: none; }
          #sort-help p { margin: 0 0 6px; }
          #sort-help p:last-child { margin-bottom: 0; }
          #chat-list {
            flex: 1;
            overflow-y: auto;
            margin: 0;
            padding: 0;
            list-style: none;
          }
          #chat-list li {
            padding: 8px 12px;
            border-bottom: 1px solid #eef0f2;
            cursor: pointer;
          }
          #chat-list li:hover { background: #f5f8fc; }
          #chat-list li.active { background: #e3eefb; }
          .chat-nick {
            font-weight: 600;
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
          }
          .chat-meta { overflow-wrap: anywhere; }
          .chat-meta {
            margin-top: 2px;
            font-size: 12px;
            color: #777;
            display: flex;
            gap: 8px;
            flex-wrap: wrap;
          }
          #content {
            flex: 1;
            min-width: 0;
            display: flex;
            flex-direction: column;
          }
          #chat-body {
            flex: 1;
            min-height: 0;
            display: flex;
          }
          #chat-header {
            display: flex;
            gap: 10px;
            align-items: flex-start;
            padding: 12px 16px;
            background: #fff;
            border-bottom: 1px solid #d8dade;
            font-weight: 600;
          }
          #chat-header-info {
            flex: 1;
            min-width: 0;
            overflow-wrap: anywhere;
          }
          #chat-header .chat-meta { font-weight: 400; }
          #back-button {
            display: none;
            border: 1px solid #c9ccd1;
            background: #fff;
            border-radius: 4px;
            padding: 6px 10px;
            font-size: 13px;
            cursor: pointer;
            color: #333;
            flex: 0 0 auto;
          }
          #messages {
            flex: 1;
            min-width: 0;
            overflow-y: auto;
            padding: 16px;
            display: flex;
            flex-direction: column;
            gap: 10px;
          }
          #chart-panel {
            width: 300px;
            min-width: 240px;
            display: flex;
            flex-direction: column;
            background: #fff;
            border-left: 1px solid #d8dade;
            padding: 10px;
            gap: 8px;
            overflow-y: auto;
          }
          #chart-panel[hidden] { display: none; }
          #chart-title {
            font-size: 12px;
            color: #555;
            display: flex;
            justify-content: space-between;
            align-items: center;
            gap: 6px;
          }
          #chart-level {
            font-weight: 600;
            color: #333;
            overflow-wrap: anywhere;
          }
          #chart-up {
            border: 1px solid #c9ccd1;
            background: #fff;
            border-radius: 4px;
            padding: 2px 8px;
            font-size: 12px;
            cursor: pointer;
            color: #333;
            flex: 0 0 auto;
          }
          #chart-up[hidden] { display: none; }
          #chart-body {
            display: flex;
            gap: 4px;
          }
          #chart-y {
            position: relative;
            flex: 0 0 32px;
            width: 32px;
            height: 160px;
          }
          .chart-y-label {
            position: absolute;
            right: 0;
            transform: translateY(50%);
            font-size: 10px;
            line-height: 1;
            color: #999;
            white-space: nowrap;
          }
          #chart-right {
            flex: 1;
            min-width: 0;
          }
          #chart {
            position: relative;
            display: flex;
            align-items: flex-end;
            gap: 2px;
            height: 160px;
            border-left: 1px solid #ebebeb;
            border-bottom: 1px solid #ebebeb;
          }
          #chart[hidden] { display: none; }
          .chart-grid {
            position: absolute;
            left: 0;
            right: 0;
            border-top: 1px dashed #ebebeb;
            pointer-events: none;
          }
          .chart-bar {
            flex: 1;
            min-width: 2px;
            min-height: 2px;
            background: rgba(59, 120, 184, 0.3);
            border-radius: 2px 2px 0 0;
            cursor: pointer;
            position: relative;
            transition: background-color 0.15s;
          }
          .chart-bar:hover { background: rgba(59, 120, 184, 0.5); }
          .chart-bar.active { background: #3b78b8; }
          .chart-bar:focus-visible { outline: 2px solid #f0a020; outline-offset: 1px; }
          .chart-bar.zero {
            background: #eef0f2;
            min-height: 1px;
            cursor: default;
          }
          .chart-bar.zero:hover { background: #eef0f2; }
          #chart-labels {
            display: flex;
            gap: 2px;
            height: 18px;
            margin-top: 2px;
            font-size: 10px;
            color: #666;
          }
          .chart-label {
            flex: 1;
            min-width: 0;
            text-align: center;
            white-space: nowrap;
            overflow: hidden;
          }
          #chart-tooltip {
            position: fixed;
            z-index: 10;
            padding: 4px 8px;
            border: 1px solid #ccc;
            border-radius: 5px;
            background: #fff;
            color: #333;
            font-size: 12px;
            line-height: 1.3;
            pointer-events: none;
            box-shadow: 0 2px 6px rgba(0, 0, 0, 0.12);
            max-width: 240px;
          }
          #chart-tooltip[hidden] { display: none; }
          #chart-tooltip b { font-weight: 600; }
          #chart-hint {
            font-size: 11px;
            color: #999;
            line-height: 1.35;
          }
          #chart-info {
            font-size: 12px;
            color: #555;
            min-height: 32px;
            line-height: 1.35;
          }
          .message.highlight {
            outline: 2px solid #f0a020;
          }
          .message {
            max-width: 70%;
            align-self: flex-start;
            background: #fff;
            border: 1px solid #e1e4e8;
            border-radius: 8px;
            padding: 6px 10px;
          }
          .message.my {
            align-self: flex-end;
            background: #dcf0d4;
            border-color: #b9dfab;
          }
          .message-head {
            font-size: 12px;
            color: #777;
            margin-bottom: 2px;
            display: flex;
            gap: 8px;
            flex-wrap: wrap;
          }
          .message.my .message-head { justify-content: flex-end; }
          .message-sender { font-weight: 600; color: #555; overflow-wrap: anywhere; }
          .message-text {
            white-space: pre-wrap;
            word-break: break-word;
            overflow-wrap: anywhere;
          }
          .empty {
            color: #888;
            padding: 16px;
          }
          @media (max-width: 700px) {
            body { flex-direction: column; }
            #sidebar {
              width: 100%;
              min-width: 0;
              flex: 1;
              border-right: none;
            }
            body.chat-open #sidebar { display: none; }
            #content {
              display: none;
            }
            body.chat-open #content {
              display: flex;
              flex: 1;
              min-height: 0;
            }
            #back-button { display: inline-block; }
            #sort-bar { flex-wrap: wrap; }
            #sort-select { min-height: 32px; font-size: 14px; }
            #sort-direction, #sort-help-button { min-height: 32px; min-width: 36px; font-size: 14px; }
            #chat-list li { padding: 12px; }
            #chat-body { flex-direction: column-reverse; }
            #chart-panel {
              width: 100%;
              min-width: 0;
              border-left: none;
              border-top: 1px solid #d8dade;
              flex: 0 0 auto;
              padding: 8px 12px;
            }
            #chart, #chart-y { height: 80px; }
            #chart-hint { display: none; }
            #messages { padding: 12px; }
            .message { max-width: 85%; }
          }
        </style>
        </head>
        <body>
        <aside id="sidebar">
          <div id="sort-bar">
            <label for="sort-select">Сортировать по:</label>
            <select id="sort-select"></select>
            <button id="sort-direction" type="button" title="Направление сортировки"></button>
            <button id="sort-help-button" type="button" title="Справка по сортировке">?</button>
          </div>
          <div id="sort-help" hidden></div>
          <ul id="chat-list"></ul>
        </aside>
        <main id="content">
          <div id="chat-header">
            <button id="back-button" type="button" title="К списку чатов">← Назад</button>
            <div id="chat-header-info"></div>
          </div>
          <div id="chat-body">
            <div id="messages"><div class="empty">Выберите чат слева</div></div>
            <aside id="chart-panel" hidden>
              <div id="chart-title">
                <span id="chart-level"></span>
                <button id="chart-up" type="button" title="На уровень выше" hidden>←</button>
              </div>
              <div id="chart-body">
                <div id="chart-y"></div>
                <div id="chart-right">
                  <div id="chart" role="group"></div>
                  <div id="chart-labels"></div>
                </div>
              </div>
              <div id="chart-info"></div>
              <div id="chart-hint">Клик по столбцу — перейти к переписке за период</div>
              <div id="chart-tooltip" hidden></div>
            </aside>
          </div>
        </main>

        <script src="data.js"></script>
        <script>
        (function () {
          var payload = window.QIP_DATA || { MyNick: '', Chats: [] };
          var chats = payload.Chats || [];
          var myNick = payload.MyNick || '';

          chats.forEach(function (chat) {
            var messages = chat.Messages || [];
            var first = null, last = null;
            messages.forEach(function (m) {
              var t = Date.parse(m.Time);
              if (isNaN(t)) return;
              if (first === null || t < first) first = t;
              if (last === null || t > last) last = t;
            });
            chat._count = messages.length;
            chat._first = first;
            chat._last = last;
          });

          var sortOptions = [
            { key: 'last', label: 'Последнему сообщению', hint: 'По дате последнего (самого свежего) сообщения чата — когда в чате последний раз что-то писали.', compare: function (a, b) { return (a._last || 0) - (b._last || 0); }, defaultDesc: true },
            { key: 'first', label: 'Первому сообщению', hint: 'По дате первого (самого раннего) сообщения чата — когда чат начался.', compare: function (a, b) { return (a._first || 0) - (b._first || 0); }, defaultDesc: true },
            { key: 'count', label: 'Количеству сообщений', hint: 'По числу сообщений в чате.', compare: function (a, b) { return a._count - b._count; }, defaultDesc: true },
            { key: 'name', label: 'Имени', hint: 'По нику контакта (без учёта регистра).', compare: function (a, b) { return a.Nick.localeCompare(b.Nick, 'ru', { sensitivity: 'base' }); }, defaultDesc: false },
            { key: 'uin', label: 'UIN', hint: 'По UIN контакта: числовые UIN сравниваются как числа.', compare: function (a, b) { return compareUin(a.Uin, b.Uin); }, defaultDesc: false }
          ];

          var sortKey = 'last';
          var sortDesc = true;
          var activeChat = null;

          var sortSelect = document.getElementById('sort-select');
          var sortDirection = document.getElementById('sort-direction');
          var sortHelpButton = document.getElementById('sort-help-button');
          var sortHelp = document.getElementById('sort-help');
          var chatList = document.getElementById('chat-list');
          var chatHeaderInfo = document.getElementById('chat-header-info');
          var backButton = document.getElementById('back-button');
          var messagesEl = document.getElementById('messages');
          var chartPanel = document.getElementById('chart-panel');
          var chartEl = document.getElementById('chart');
          var chartLabelsEl = document.getElementById('chart-labels');
          var chartInfoEl = document.getElementById('chart-info');
          var chartLevelEl = document.getElementById('chart-level');
          var chartUpButton = document.getElementById('chart-up');
          var chartYEl = document.getElementById('chart-y');
          var chartTooltipEl = document.getElementById('chart-tooltip');

          var chartLevel = 'years';
          var chartYear = 0;
          var chartMonth = 0;
          var chartSelected = -1;
          var chartBars = [];
          var messageTimes = [];
          var messageEls = [];

          backButton.addEventListener('click', function () {
            document.body.classList.remove('chat-open');
          });

          function compareUin(a, b) {
            a = String(a || ''); b = String(b || '');
            var na = /^\d+$/.test(a), nb = /^\d+$/.test(b);
            if (na && nb) return Number(a) - Number(b);
            if (na !== nb) return na ? -1 : 1;
            return a.localeCompare(b);
          }

          function formatDate(ms) {
            if (!ms) return '—';
            var d = new Date(ms);
            function p(n) { return n < 10 ? '0' + n : '' + n; }
            return d.getFullYear() + '-' + p(d.getMonth() + 1) + '-' + p(d.getDate()) + ' ' + p(d.getHours()) + ':' + p(d.getMinutes());
          }

          function formatMessageTime(value) {
            var d = new Date(value);
            if (isNaN(d.getTime())) return String(value);
            function p(n) { return n < 10 ? '0' + n : '' + n; }
            return p(d.getDate()) + '.' + p(d.getMonth() + 1) + '.' + d.getFullYear() + ' ' + p(d.getHours()) + ':' + p(d.getMinutes()) + ':' + p(d.getSeconds());
          }

          function initSortControls() {
            sortOptions.forEach(function (opt) {
              var option = document.createElement('option');
              option.value = opt.key;
              option.textContent = opt.label;
              sortSelect.appendChild(option);
            });
            sortSelect.value = sortKey;

            sortSelect.addEventListener('change', function () {
              sortKey = sortSelect.value;
              var opt = currentComparator();
              sortDesc = opt.defaultDesc;
              renderSortDirection();
              renderChatList();
            });

            sortDirection.addEventListener('click', function () {
              sortDesc = !sortDesc;
              renderSortDirection();
              renderChatList();
            });

            renderSortHelp();
            sortHelpButton.addEventListener('click', function () {
              sortHelp.hidden = !sortHelp.hidden;
              sortHelpButton.title = sortHelp.hidden ? 'Справка по сортировке' : 'Скрыть справку';
            });

            renderSortDirection();
          }

          function renderSortDirection() {
            sortDirection.textContent = sortDesc ? '▼' : '▲';
            sortDirection.title = sortDesc ? 'По убыванию' : 'По возрастанию';

            var opt = currentComparator();
            sortSelect.title = opt.hint;
            var selected = sortSelect.children[sortSelect.selectedIndex];
            if (selected) selected.title = opt.hint;
          }

          function renderSortHelp() {
            function addParagraph(parts) {
              var p = document.createElement('p');
              parts.forEach(function (part) {
                if (typeof part === 'string') {
                  p.appendChild(document.createTextNode(part));
                } else {
                  var b = document.createElement('b');
                  b.textContent = part.bold;
                  p.appendChild(b);
                  if (part.rest) p.appendChild(document.createTextNode(part.rest));
                }
                if (part.br) p.appendChild(document.createElement('br'));
              });
              sortHelp.appendChild(p);
            }

            addParagraph(['Сортировка упорядочивает список чатов слева. Сообщения внутри чата идут в хронологическом порядке.']);
            addParagraph([
              { bold: 'Последнее сообщение', rest: ' — дата самого свежего сообщения чата (когда последний раз была переписка).', br: true },
              { bold: 'Первое сообщение', rest: ' — дата самого раннего сообщения чата (когда чат начался).', br: true },
              { bold: 'Количество сообщений', rest: ' — число сообщений в чате.', br: true },
              { bold: 'Имя', rest: ', ' },
              { bold: 'UIN', rest: ' — по нику и UIN контакта.' }
            ]);
            addParagraph([
              { bold: '▼', rest: ' — по убыванию, ' },
              { bold: '▲', rest: ' — по возрастанию; кнопка переключает направление. При равных значениях сначала идут чаты с большим числом сообщений, затем по имени. Чат без дат считается самым старым.' }
            ]);
          }

          function currentComparator() {
            for (var i = 0; i < sortOptions.length; i++) {
              if (sortOptions[i].key === sortKey) return sortOptions[i];
            }
            return sortOptions[0];
          }

          function renderChatList() {
            var opt = currentComparator();
            var sorted = chats.slice().sort(function (a, b) {
              var r = opt.compare(a, b) || (b._count - a._count) || a.Nick.localeCompare(b.Nick, 'ru');
              return sortDesc ? -r : r;
            });

            chatList.textContent = '';
            sorted.forEach(function (chat) {
              var li = document.createElement('li');
              if (chat === activeChat) li.className = 'active';

              var nick = document.createElement('div');
              nick.className = 'chat-nick';
              nick.textContent = chat.Nick || '(без имени)';

              var meta = document.createElement('div');
              meta.className = 'chat-meta';
              var uin = document.createElement('span');
              uin.textContent = 'UIN ' + (chat.SourceUin || chat.Uin || '—');
              var cnt = document.createElement('span');
              cnt.textContent = chat._count + ' сообщ.';
              var last = document.createElement('span');
              last.textContent = formatDate(chat._last);
              meta.appendChild(uin);
              meta.appendChild(cnt);
              meta.appendChild(last);

              li.appendChild(nick);
              li.appendChild(meta);

              if (chat.Nicks && chat.Nicks.length > 1) {
                var nicks = document.createElement('div');
                nicks.className = 'chat-meta';
                nicks.textContent = 'Ники: ' + chat.Nicks.join(', ');
                li.appendChild(nicks);
              }
              li.addEventListener('click', function () {
                activeChat = chat;
                renderChatList();
                renderChat(chat);
                document.body.classList.add('chat-open');
              });
              chatList.appendChild(li);
            });

            if (sorted.length === 0) {
              var empty = document.createElement('div');
              empty.className = 'empty';
              empty.textContent = 'Нет чатов';
              chatList.appendChild(empty);
            }
          }

          function renderChat(chat) {
            chatHeaderInfo.textContent = '';
            var title = document.createElement('div');
            title.textContent = chat.Nick || '(без имени)';
            var meta = document.createElement('div');
            meta.className = 'chat-meta';
            meta.textContent = 'UIN ' + (chat.SourceUin || chat.Uin || '—') + ' · ' + chat._count + ' сообщ.' +
              (chat.Nicks && chat.Nicks.length > 0 ? ' · Ники: ' + chat.Nicks.join(', ') : '');
            chatHeaderInfo.appendChild(title);
            chatHeaderInfo.appendChild(meta);

            messagesEl.textContent = '';
            messageTimes = [];
            messageEls = [];
            (chat.Messages || []).forEach(function (m) {
              var div = document.createElement('div');
              div.className = 'message' + (m.IsMy ? ' my' : '');

              var head = document.createElement('div');
              head.className = 'message-head';
              var sender = document.createElement('span');
              sender.className = 'message-sender';
              sender.textContent = m.IsMy ? (myNick || 'Я') : (chat.Nick || 'Собеседник');
              var time = document.createElement('span');
              time.textContent = formatMessageTime(m.Time);
              head.appendChild(sender);
              head.appendChild(time);

              var text = document.createElement('div');
              text.className = 'message-text';
              text.textContent = m.Text;

              div.appendChild(head);
              div.appendChild(text);
              messagesEl.appendChild(div);

              messageEls.push(div);
              var parsed = Date.parse(m.Time);
              messageTimes.push(isNaN(parsed) ? null : new Date(parsed));
            });

            if ((chat.Messages || []).length === 0) {
              var empty = document.createElement('div');
              empty.className = 'empty';
              empty.textContent = 'Сообщений нет';
              messagesEl.appendChild(empty);
            }

            resetChart();
          }

          // ---------- Диаграмма сообщений по годам/месяцам/дням ----------

          function resetChart() {
            chartLevel = 'years';
            chartYear = 0;
            chartMonth = 0;
            chartSelected = -1;
            chartInfoEl.textContent = '';
            hideChartTooltip();
            renderChart();
          }

          // Открывает переписку в начале выбранного периода: скроллит к первому
          // сообщению периода и на мгновение подсвечивает его.
          function jumpToPeriod(year, month, day) {
            var target = null;
            for (var i = 0; i < messageTimes.length; i++) {
              var d = messageTimes[i];
              if (!d) continue;
              if (d.getFullYear() !== year) continue;
              if (month !== null && d.getMonth() !== month) continue;
              if (day !== null && d.getDate() !== day) continue;
              target = i;
              break;
            }

            if (target === null || !messageEls[target]) return;
            if (typeof messageEls[target].scrollIntoView === 'function') {
              messageEls[target].scrollIntoView({ block: 'start' });
            }
            highlightMessage(target);
          }

          function highlightMessage(index) {
            var prev = messagesEl.querySelector ? messagesEl.querySelector('.message.highlight') : null;
            if (prev && prev.classList) prev.classList.remove('highlight');
            var el = messageEls[index];
            if (el && el.classList) {
              el.classList.add('highlight');
              if (typeof setTimeout === 'function') {
                setTimeout(function () { el.classList.remove('highlight'); }, 1500);
              }
            }
          }

          function collectYears() {
            var counts = {};
            for (var i = 0; i < messageTimes.length; i++) {
              var d = messageTimes[i];
              if (!d) continue;
              var y = d.getFullYear();
              counts[y] = (counts[y] || 0) + 1;
            }
            var years = Object.keys(counts).map(Number).sort(function (a, b) { return a - b; });
            return years.map(function (y) { return { value: y, count: counts[y] }; });
          }

          function collectMonths(year) {
            var counts = [];
            for (var m = 0; m < 12; m++) counts.push(0);
            for (var i = 0; i < messageTimes.length; i++) {
              var d = messageTimes[i];
              if (!d || d.getFullYear() !== year) continue;
              counts[d.getMonth()]++;
            }
            return counts.map(function (count, m) { return { value: m, count: count }; });
          }

          function collectDays(year, month) {
            var daysInMonth = new Date(year, month + 1, 0).getDate();
            var counts = [];
            for (var d = 0; d < daysInMonth; d++) counts.push(0);
            for (var i = 0; i < messageTimes.length; i++) {
              var date = messageTimes[i];
              if (!date || date.getFullYear() !== year || date.getMonth() !== month) continue;
              counts[date.getDate() - 1]++;
            }
            return counts.map(function (count, d) { return { value: d + 1, count: count }; });
          }

          var monthNames = ['янв', 'фев', 'мар', 'апр', 'май', 'июн', 'июл', 'авг', 'сен', 'окт', 'ноя', 'дек'];
          var monthNamesFull = ['январь', 'февраль', 'март', 'апрель', 'май', 'июнь', 'июль', 'август', 'сентябрь', 'октябрь', 'ноябрь', 'декабрь'];

          // Максимум по оси Y: округляем вверх до «красивого» числа (1/2/5 × 10^n),
          // чтобы деления сетки были целыми и читаемыми.
          function niceMax(value) {
            if (value <= 0) return 1;
            var exp = Math.pow(10, Math.floor(Math.log(value) / Math.LN10));
            var fractions = [1, 2, 5, 10];
            for (var i = 0; i < fractions.length; i++) {
              var candidate = fractions[i] * exp;
              if (candidate >= value) return candidate;
            }
            return 10 * exp;
          }

          function formatCount(n) {
            return String(n).replace(/\B(?=(\d{3})+(?!\d))/g, ' ');
          }

          function renderChart() {
            if (!activeChat || messageTimes.length === 0) {
              chartPanel.hidden = true;
              return;
            }

            hideChartTooltip();

            var bars, labels, levelText;
            if (chartLevel === 'years') {
              bars = collectYears();
              labels = bars.map(function (b) { return String(b.value); });
              levelText = 'Сообщения по годам';
            } else if (chartLevel === 'months') {
              bars = collectMonths(chartYear);
              labels = bars.map(function (b) { return monthNames[b.value]; });
              levelText = 'Месяцы ' + chartYear;
            } else {
              bars = collectDays(chartYear, chartMonth);
              labels = bars.map(function (b) { return String(b.value); });
              levelText = monthNamesFull[chartMonth] + ' ' + chartYear;
            }

            chartPanel.hidden = false;
            chartLevelEl.textContent = levelText;
            chartUpButton.hidden = chartLevel === 'years';
            chartEl.setAttribute('aria-label', levelText + ': столбцы по числу сообщений');

            var max = 0;
            bars.forEach(function (b) { if (b.count > max) max = b.count; });
            var top = niceMax(max);
            var steps = 4;

            // Сетка и подписи оси Y.
            chartEl.textContent = '';
            chartYEl.textContent = '';
            chartLabelsEl.textContent = '';
            for (var s = 0; s <= steps; s++) {
              var value = Math.round(top * s / steps);
              if (s > 0) {
                var grid = document.createElement('div');
                grid.className = 'chart-grid';
                grid.style.bottom = Math.round(s / steps * 100) + '%';
                chartEl.appendChild(grid);
              }
              if (s > 0) {
                var yLabel = document.createElement('div');
                yLabel.className = 'chart-y-label';
                yLabel.style.bottom = Math.round(s / steps * 100) + '%';
                yLabel.textContent = formatCount(value);
                chartYEl.appendChild(yLabel);
              }
            }

            chartBars = [];
            bars.forEach(function (bar, index) {
              var div = document.createElement('div');
              var heightPercent = top > 0 ? bar.count / top * 100 : 0;
              div.className = 'chart-bar' + (bar.count === 0 ? ' zero' : '');
              if (index === chartSelected && bar.count > 0) div.className += ' active';
              if (bar.count > 0) div.style.height = heightPercent + '%';

              var label = labelFor(bar, index);
              var countText = bar.count + ' ' + plural(bar.count, 'сообщение', 'сообщения', 'сообщений');
              if (bar.count > 0) {
                div.tabIndex = 0;
                div.setAttribute('role', 'button');
                div.setAttribute('aria-label', label + ': ' + countText);
                div.addEventListener('click', function () {
                  onBarClick(index);
                });
                div.addEventListener('keydown', function (e) {
                  if (e.key === 'Enter' || e.key === ' ') {
                    e.preventDefault();
                    onBarClick(index);
                  }
                });
                div.addEventListener('mouseenter', function () {
                  showChartTooltip(div, label, bar.count);
                });
                div.addEventListener('focus', function () {
                  showChartTooltip(div, label, bar.count);
                });
                div.addEventListener('mouseleave', hideChartTooltip);
                div.addEventListener('blur', hideChartTooltip);
              }
              chartEl.appendChild(div);
              chartBars.push(div);

              var labelEl = document.createElement('div');
              labelEl.className = 'chart-label';
              // На уровне дней подписываем не каждый день, чтобы не слипались.
              if (chartLevel === 'days') {
                labelEl.textContent = (index === 0 || (index + 1) % 5 === 0 || index === bars.length - 1)
                  ? String(bar.value) : '';
              } else {
                labelEl.textContent = labels[index];
              }
              if (labelEl.textContent) labelEl.title = label;
              chartLabelsEl.appendChild(labelEl);
            });
          }

          function showChartTooltip(anchor, label, count) {
            chartTooltipEl.textContent = '';
            chartTooltipEl.appendChild(document.createTextNode(label + ': '));
            var b = document.createElement('b');
            b.textContent = formatCount(count);
            chartTooltipEl.appendChild(b);
            chartTooltipEl.appendChild(document.createTextNode(' ' + plural(count, 'сообщение', 'сообщения', 'сообщений')));
            chartTooltipEl.hidden = false;

            var rect = anchor.getBoundingClientRect();
            var tip = chartTooltipEl.getBoundingClientRect();
            var left = Math.max(4, Math.min(rect.left + rect.width / 2 - tip.width / 2, window.innerWidth - tip.width - 4));
            var top = rect.top - tip.height - 6;
            if (top < 4) top = rect.bottom + 6;
            chartTooltipEl.style.left = Math.round(left) + 'px';
            chartTooltipEl.style.top = Math.round(top) + 'px';
          }

          function hideChartTooltip() {
            chartTooltipEl.hidden = true;
          }

          function plural(n, one, few, many) {
            var n10 = Math.abs(n) % 100;
            var n1 = n10 % 10;
            if (n10 > 10 && n10 < 20) return many;
            if (n1 > 1 && n1 < 5) return few;
            if (n1 === 1) return one;
            return many;
          }

          function labelFor(bar, index) {
            if (chartLevel === 'years') return String(bar.value);
            if (chartLevel === 'months') return monthNamesFull[bar.value] + ' ' + chartYear;
            return String(bar.value) + ' ' + monthNames[chartMonth] + ' ' + chartYear;
          }

          function onBarClick(index) {
            if (chartLevel === 'years') {
              var years = collectYears();
              if (!years[index]) return;
              chartYear = years[index].value;
              chartLevel = 'months';
              chartSelected = -1;
              chartInfoEl.textContent = 'Год ' + chartYear + ': ' + formatCount(years[index].count) + ' ' + plural(years[index].count, 'сообщение', 'сообщения', 'сообщений');
              jumpToPeriod(chartYear, null, null);
              renderChart();
            } else if (chartLevel === 'months') {
              chartMonth = index;
              chartLevel = 'days';
              chartSelected = -1;
              chartInfoEl.textContent = monthNamesFull[chartMonth] + ' ' + chartYear;
              jumpToPeriod(chartYear, chartMonth, null);
              renderChart();
            } else {
              var day = index + 1;
              chartSelected = index;
              chartInfoEl.textContent = day + ' ' + monthNames[chartMonth] + ' ' + chartYear;
              jumpToPeriod(chartYear, chartMonth, day);
              renderChart();
            }
          }

          chartUpButton.addEventListener('click', function () {
            if (chartLevel === 'days') {
              chartLevel = 'months';
              chartSelected = -1;
            } else if (chartLevel === 'months') {
              chartLevel = 'years';
              chartSelected = -1;
            }
            chartInfoEl.textContent = '';
            renderChart();
          });

          initSortControls();
          renderChatList();
        })();
        </script>
        </body>
        </html>
        """;
}
