# QIParser — agent notes

Console utility (.NET 10, no NuGet deps, no test project) that converts QIP/QIP Infium/QIP 2010
history files (`*.AHF`, `*.BHD`, `*.QHF`) into UTF-8 `.txt` and/or a self-contained `index.html`
(HTML+CSS+vanilla JS+embedded JSON, works over `file://`). Single flat project: `QIParser.csproj`.

## Commands
- Build (the only automated check): `dotnet build QIParser.csproj` — local SDK may be newer (e.g. 11.x); TFM stays `net10.0`.
- Run: `dotnet run --project QIParser.csproj` — fully interactive (`Console.ReadLine`): history folder,
  nested folders Y/N, your nick, output folder, output format (1 TXT / 2 HTML / 3 Both). Creates a
  `Конвертация <ddMMyyyy_HHmmss>` subfolder there; HTML mode writes `index.html` + `data.js` for all files;
  in "Both" mode TXT files go to a `TXT` subfolder.
- No tests, no linters. End-to-end verification needs a real `.QHF` file + scripted stdin.

## Version bumps
Version is duplicated in two places — bump together:
- `QIParser.csproj`: `Version`, `AssemblyVersion`, `FileVersion`
- banner string in `Program.cs` (`QIParser, версия X.Y.Z.`)

## Architecture
- `Program.cs` — interactive entrypoint, file discovery via pattern `*.?hf`, per-file `ReadFile` which groups files by normalized `Uin` (digits only, domain after `@` stripped; raw value kept in `SourceUin` for display) into one `HistoryChat` (multiset dedup by `(IsMy, Time, Text)` so overlapping/duplicate files don't double messages, keeps all distinct nicks, sums `Size`), then sorts each chat's messages by time, writes one TXT per UIN (`WriteTxtFile`), filename sanitizing. Catches per-file exceptions and only prints the filename (no details).
- `QHFReader.cs` — the parser. **No namespace** (global type), `IDisposable`. Header is Big-Endian: 3-char `QHF` signature, 1-byte version (`QHFVersion`), size, 10+16 skipped bytes, `MsgCount` (count of messages), `LastMessageId` (last/max message ID — NOT a count: may be greater than `MsgCount` when messages were deleted, so don't treat mismatch as an error), reserved Int16, then length-prefixed UIN and Nick. Messages are read as `(Int16 type, Int16 size, payload)` triplets; see `README.md` for the byte layout — README is the format spec, keep it in sync with parsing changes.
- `Utils/HistoryWriter.cs` — TXT output formatting (header block from merged `HistoryChat`: size, message count, UIN, `Nickname: a, b`; body `sender [dd.MM.yyyy HH:mm:ss]` + text).
- `Utils/HtmlWriter.cs` — HTML output into two files: `index.html` (UI template as a raw string in the class) + `data.js` (`window.QIP_DATA = {"MyNick":..., "Chats":[...]};`, `<` escaped to `\u003c`). `index.html` loads `data.js` via `<script src="data.js">` (fetch of local JSON fails on `file://`). Left sidebar = chat list with a "Сортировать по:" `<select>` (last/first message, count, name, UIN) + direction toggle button + "?" help toggle (`#sort-help`, built via DOM, explains sorting semantics); center = selected chat history. Right side = `#chart-panel`, a messages bar chart with three drill-down levels (years → months of a year → days of a month), built from an in-memory `chatStats` aggregate (`buildChatStats`, one pass over messages); years span the whole first..last range including empty ones, months are always 12, days match the month length; clicking a bar calls `jumpToPeriod` (scroll + highlight), the `#chart-up` button goes one level up, and empty bars are not clickable. Responsive: `@media (max-width: 700px)` shows one pane at a time (`body.chat-open` toggles list↔chat, `#back-button` returns to list); the chart panel then sits above the message feed. All rendering uses `textContent` (no innerHTML) so message text is XSS-safe.
- `Utils/BinaryReaderBE.cs` — Big-Endian `BinaryReader` subclass. All numeric reads must go through it, never raw `BinaryReader`.
- `Utils/DateTimeHelper.cs` — Unix seconds → local `DateTime`.
- `Models/` — `QHFMessage`, `QHFVersion` (Unknown=1, Qip2010=2, QipInfiumOrHigher=3), `QHFMessageType` (field type codes), `HistoryChat` (merged contact: `Nick`, `Nicks`, `Uin`, `Size`, `Messages`) / `HistoryMessage` (output DTOs).

## Parsing gotchas
- Message-text length field is `Int32` for `QipInfiumOrHigher` and `UInt16` for older versions — intentional asymmetry (commit `74f5b57`).
- Text bytes use positional XOR-ish `DecodeBytes` (`255 - b - i - 1`, index-dependent); `QHFVersion.Unknown` files apply it twice.
- Parse anomalies (bad signature, msg count mismatch, block-size mismatch) are `Console.WriteLine`'d, not thrown — the reader keeps going. Preserve that: don't convert to exceptions.
- Real history files contain zero-filled holes (deleted/corrupted records) and trailing zero padding. `GetNextMessage` validates each record (`IsZeroRecord`, `IsValidRecord`: signature=1, blockSize == msgSize + headerLen - 6, text inside file) and resyncs to the next valid record (`TryResync`), so one bad record no longer cascades into a stream of block-size mismatches. Verified against ~1348 real files: 0 block-size warnings.
- `QHFReader` exposes stream position via `fs` and reads raw with `fs.Position`/`fs.Length` checks in `GetNextMessage`.
- Some real files start with an empty placeholder record (id=1, time=0, text length 0, kind 1). `GetNextMessage` skips records where `Time == DateTimeHelper.UnixStart` and text is empty (`IsEmptyPlaceholderRecord`) — they are not messages; empty messages with a real date are kept.
- Comments and console output are Russian; keep new strings in Russian.

## Git workflow
- Every task/bug gets its own branch off `master`: `feature/<short-name>` for new functionality,
  `fix/<short-name>` for bug fixes.
- Changes go to `master` only through a PR from that branch; no direct commits/pushes to `master`.
- After the PR is merged: switch back to `master`, `git pull`, and delete the merged branch
  (local and `origin`).
- GitHub operations (pull requests, issues, reviews, branches, files) go through the GitHub MCP
  server — find its tools with `search({ namespace: 'github' })` in Code Mode. Do not shell out
  to `gh`; it is not installed here and must not be attempted.

## Other files
- `ISSUE_DRAFT.md` — untracked original draft spec for the HTML converter (implemented, see GitHub issue #6).
- `.gitignore` covers `.idea`, `bin`, `obj`. `ISSUE_DRAFT.md` is untracked.
