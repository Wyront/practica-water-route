using System.Drawing.Printing;
using System.Globalization;
using System.Text;

namespace WaterRoute.Infrastructure;

/// <summary>Чтение и запись CSV (UTF-8 с BOM, разделитель «;» — открывается в Excel без настроек).</summary>
public static class CsvTools
{
    public static void Write(string path, IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string>> rows)
    {
        using var writer = new StreamWriter(path, false, new UTF8Encoding(true));
        writer.WriteLine(string.Join(";", headers.Select(Escape)));
        foreach (var row in rows)
            writer.WriteLine(string.Join(";", row.Select(Escape)));
    }

    private static string Escape(string? value)
    {
        value ??= string.Empty;
        // Защита от «CSV-инъекции»: ячейки, которые Excel воспримет как формулу, помечаем апострофом.
        if (value.Length > 0 && (value[0] is '=' or '@' ||
            (value[0] is '+' or '-' && value.Length > 1 && !char.IsDigit(value[1]))))
            value = "'" + value;
        return value.IndexOfAny([';', '"', '\n', '\r']) >= 0 ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
    }

    /// <summary>Читает CSV; разделитель («;», «,» или табуляция) определяется по первой строке.</summary>
    public static List<string[]> Read(string path)
    {
        var text = File.ReadAllText(path, Encoding.UTF8).TrimStart('\uFEFF');
        var firstLine = text.Split('\n', 2)[0];
        var delimiter = new[] { ';', ',', '\t' }.OrderByDescending(d => firstLine.Count(c => c == d)).First();

        var rows = new List<string[]>();
        var fields = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;

        void EndField() { fields.Add(field.ToString().Trim()); field.Clear(); }
        void EndRow()
        {
            EndField();
            if (fields.Any(f => f.Length > 0)) rows.Add(fields.ToArray());
            fields.Clear();
        }

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (inQuotes)
            {
                if (c == '"' && i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                else if (c == '"') inQuotes = false;
                else field.Append(c);
            }
            else if (c == '"') inQuotes = true;
            else if (c == delimiter) EndField();
            else if (c == '\n') EndRow();
            else if (c != '\r') field.Append(c);
        }
        if (field.Length > 0 || fields.Count > 0) EndRow();
        return rows;
    }
}

/// <summary>Экспорт таблицы в PDF через системный принтер «Microsoft Print to PDF» (есть в Windows 10/11).</summary>
public static class PdfTools
{
    public static void WriteTable(string path, string title, IReadOnlyList<string> headers, IReadOnlyList<string[]> rows,
        IReadOnlyList<string>? infoLines = null)
    {
        var document = new PrintDocument { DocumentName = title };
        document.PrinterSettings.PrinterName = "Microsoft Print to PDF";
        if (!document.PrinterSettings.IsValid)
            throw new InvalidOperationException("В системе нет принтера «Microsoft Print to PDF». Сохраните данные в CSV.");

        document.PrinterSettings.PrintToFile = true;
        document.PrinterSettings.PrintFileName = path;
        document.DefaultPageSettings.Landscape = true;
        document.DefaultPageSettings.Margins = new Margins(40, 40, 40, 40);

        using var titleFont = new Font("Segoe UI", 15F, FontStyle.Bold);
        using var headFont = new Font("Segoe UI", 8.5F, FontStyle.Bold);
        using var bodyFont = new Font("Segoe UI", 8.5F);
        using var smallFont = new Font("Segoe UI", 8F);
        var nextRow = 0;
        var page = 0;
        float[]? widths = null;

        document.PrintPage += (_, e) =>
        {
            var g = e.Graphics!;
            var area = e.MarginBounds;
            page++;
            float y = area.Top;

            g.DrawString(title, titleFont, Brushes.Black, area.Left, y);
            y += 30;
            g.DrawString($"Сформировано: {DateTime.Now:dd.MM.yyyy HH:mm}   ·   Записей: {rows.Count}", smallFont, Brushes.Gray, area.Left, y);
            y += 20;
            if (page == 1 && infoLines != null)
                foreach (var line in infoLines)
                {
                    g.DrawString(line, bodyFont, Brushes.Black, area.Left, y);
                    y += 18;
                }
            y += 6;

            if (widths == null)
            {
                var weights = new float[headers.Count];
                for (var c = 0; c < headers.Count; c++)
                {
                    var longest = Math.Max(headers[c].Length, rows.Take(200).Select(r => (r.Length > c ? r[c] : "").Length).DefaultIfEmpty(0).Max());
                    weights[c] = Math.Clamp(longest, 6, 38);
                }
                var sum = weights.Sum();
                widths = weights.Select(w => w / sum * area.Width).ToArray();
            }

            var rowHeight = 22f;
            void DrawRow(string[] cells, Font font, Brush? background)
            {
                if (background != null) g.FillRectangle(background, area.Left, y, area.Width, rowHeight);
                float x = area.Left;
                for (var c = 0; c < widths!.Length; c++)
                {
                    var rect = new RectangleF(x + 3, y + 3, widths[c] - 6, rowHeight - 4);
                    using var format = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
                    g.DrawString(c < cells.Length ? cells[c] : "", font, Brushes.Black, rect, format);
                    x += widths[c];
                }
                g.DrawLine(Pens.LightGray, area.Left, y + rowHeight, area.Right, y + rowHeight);
                y += rowHeight;
            }

            DrawRow(headers.ToArray(), headFont, Brushes.Gainsboro);
            while (nextRow < rows.Count && y + rowHeight < area.Bottom - 20)
                DrawRow(rows[nextRow++], bodyFont, null);

            g.DrawString($"Стр. {page}", smallFont, Brushes.Gray, area.Right - 40, area.Bottom - 6);
            e.HasMorePages = nextRow < rows.Count;
        };

        document.Print();
    }
}

/// <summary>Диалог «Экспорт»: выбор имени файла и формата (CSV или PDF).</summary>
public static class ExportUi
{
    public static void Run(IWin32Window? owner, string title, IReadOnlyList<string> headers, IReadOnlyList<string[]> rows,
        IReadOnlyList<string>? infoLines = null)
    {
        if (rows.Count == 0)
        {
            UiErrors.Info("Нет данных для экспорта.", owner);
            return;
        }

        using var dialog = new SaveFileDialog
        {
            Title = "Экспорт данных",
            FileName = $"{Sanitize(title)}_{DateTime.Now:yyyyMMdd_HHmm}",
            Filter = "CSV (Excel)|*.csv|PDF|*.pdf",
            AddExtension = true,
            OverwritePrompt = true
        };
        if (dialog.ShowDialog(owner) != DialogResult.OK) return;

        try
        {
            if (Path.GetExtension(dialog.FileName).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
                PdfTools.WriteTable(dialog.FileName, title, headers, rows, infoLines);
            else
                CsvTools.Write(dialog.FileName, headers, rows);
            UiErrors.Info($"Файл сохранён:\n{dialog.FileName}", owner);
        }
        catch (Exception ex)
        {
            UiErrors.Warn($"Не удалось сохранить файл: {ex.Message}", owner);
        }
    }

    public static void FromGrid(IWin32Window? owner, string title, DataGridView grid)
    {
        var headers = grid.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).Select(c => c.HeaderText).ToList();
        var rows = grid.Rows.Cast<DataGridViewRow>().Where(r => !r.IsNewRow)
            .Select(r => r.Cells.Cast<DataGridViewCell>().Where(c => c.OwningColumn.Visible)
                .Select(c => Convert.ToString(c.Value) ?? "").ToArray())
            .ToList();
        Run(owner, title, headers, rows);
    }

    private static string Sanitize(string name) =>
        string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) || c == ' ' ? '_' : c));
}

/// <summary>Форматирование значений из БД для отображения.</summary>
public static class Fmt
{
    public static string Default(object? v) => v switch
    {
        null or DBNull => "",
        DateTime d => d.TimeOfDay == TimeSpan.Zero ? d.ToString("dd.MM.yyyy") : d.ToString("dd.MM.yyyy HH:mm"),
        TimeSpan t => t.ToString(@"hh\:mm"),
        bool b => b ? "Да" : "Нет",
        decimal m => m.ToString("0.##", CultureInfo.CurrentCulture),
        double dbl => dbl.ToString("0.##", CultureInfo.CurrentCulture),
        _ => Convert.ToString(v, CultureInfo.CurrentCulture) ?? ""
    };

    public static string YesNo(object? v) => v != null && v is not DBNull && Convert.ToInt32(v is bool b ? (b ? 1 : 0) : v) != 0 ? "Да" : "Нет";

    public static string Rub(object? kopecks) =>
        kopecks == null || kopecks is DBNull ? "" : (Convert.ToDecimal(kopecks) / 100m).ToString("N2", CultureInfo.CurrentCulture) + " ₽";

    public static string RubDecimal(object? rub) =>
        rub == null || rub is DBNull ? "" : Convert.ToDecimal(rub).ToString("N2", CultureInfo.CurrentCulture) + " ₽";

    public static Func<object?, string> Map(IReadOnlyDictionary<string, string> map) =>
        v => v == null || v is DBNull ? "" : map.TryGetValue(Convert.ToString(v) ?? "", out var text) ? text : Convert.ToString(v) ?? "";

    public static string Window(object? start, object? end) =>
        start == null || start is DBNull ? "" : $"{Default(start)}–{Default(end)}";

    // ----- справочники статусов -----
    public static readonly IReadOnlyDictionary<string, string> OrderStatus = new Dictionary<string, string>
    {
        ["new"] = "Новый", ["planned"] = "Запланирован", ["in_delivery"] = "В доставке",
        ["delivered"] = "Доставлен", ["not_delivered"] = "Не доставлен", ["cancelled"] = "Отменён"
    };

    public static readonly IReadOnlyDictionary<string, string> RouteStatus = new Dictionary<string, string>
    {
        ["planned"] = "Запланирован", ["in_progress"] = "В пути", ["completed"] = "Завершён", ["cancelled"] = "Отменён"
    };

    public static readonly IReadOnlyDictionary<string, string> StopStatus = new Dictionary<string, string>
    {
        ["pending"] = "Ожидает", ["arrived"] = "Прибыл", ["delivered"] = "Доставлено", ["not_delivered"] = "Не доставлено"
    };

    public static readonly IReadOnlyDictionary<string, string> ProblemStatus = new Dictionary<string, string>
    {
        ["open"] = "Открыта", ["in_progress"] = "В работе", ["resolved"] = "Решена"
    };

    public static readonly IReadOnlyDictionary<string, string> ProblemCategory = new Dictionary<string, string>
    {
        ["not_delivered"] = "Не доставлено", ["client_absent"] = "Клиент не отвечает", ["damaged"] = "Повреждение тары",
        ["missing_item"] = "Отсутствует товар", ["other"] = "Другое"
    };

    public static readonly IReadOnlyDictionary<string, string> MovementKind = new Dictionary<string, string>
    {
        ["receipt"] = "Приход", ["issue"] = "Расход", ["adjustment_in"] = "Корректировка (+)", ["adjustment_out"] = "Корректировка (−)"
    };

    public static readonly IReadOnlyDictionary<string, string> NotificationType = new Dictionary<string, string>
    {
        ["note"] = "Сообщение", ["chat"] = "Чат", ["problem"] = "Проблема",
        ["order_status"] = "Заказ", ["stock_low"] = "Склад", ["container_pending"] = "Тара",
        ["route"] = "Маршрут", ["auto_assign_failed"] = "Назначение"
    };

    public static readonly IReadOnlyDictionary<string, string> ContainerKind = new Dictionary<string, string>
    {
        ["issued"] = "Выдано клиенту", ["returned"] = "Возврат от клиента"
    };

    public static readonly IReadOnlyDictionary<string, string> ConfirmationStatus = new Dictionary<string, string>
    {
        ["pending"] = "Ожидает приёмки", ["confirmed"] = "Подтверждено", ["rejected"] = "Отклонено"
    };

    /// <summary>Статус приёмки в списке тары: выдача не требует подтверждения, возврат — требует.</summary>
    public static readonly IReadOnlyDictionary<string, string> ContainerStatus = new Dictionary<string, string>
    {
        ["issued"] = "Выдано", ["pending"] = "Ожидает приёмки", ["confirmed"] = "Подтверждено", ["rejected"] = "Отклонено"
    };
}

/// <summary>Вспомогательные методы работы с процедурами.</summary>
public static class Db
{
    public static IDictionary<string, object?> Row(object? dynamicRow) => (IDictionary<string, object?>)dynamicRow!;

    public static async Task<List<IDictionary<string, object?>>> RowsAsync(IRepository repo, string proc, object? parameters = null)
    {
        var rows = await repo.QueryAsync<dynamic>(proc, parameters);
        return rows.Select(r => (IDictionary<string, object?>)r).ToList();
    }

    public static async Task<(List<IDictionary<string, object?>> Rows, int Total)> PagedAsync(IRepository repo, string proc, object? parameters)
    {
        var (rows, total) = await repo.QueryPagedAsync<dynamic>(proc, parameters);
        return (rows.Select(r => (IDictionary<string, object?>)r).ToList(), total);
    }

    /// <summary>Читает все наборы результатов процедуры (sp_order_get, sp_route_get и т. п.).</summary>
    public static async Task<List<List<Dictionary<string, object?>>>> SetsAsync(IRepository repo, string proc, object? parameters = null)
    {
        using var multi = await repo.QueryMultipleAsync(proc, parameters);
        var sets = new List<List<Dictionary<string, object?>>>();
        do
        {
            sets.Add(multi.ReadAll(r =>
            {
                var d = new Dictionary<string, object?>();
                for (var i = 0; i < r.FieldCount; i++)
                    d[r.GetName(i)] = r.IsDBNull(i) ? null : r.GetValue(i);
                return d;
            }).ToList());
        } while (multi.NextResult());
        return sets;
    }

    public static int Int(IDictionary<string, object?> row, string key) => Convert.ToInt32(row[key]);
    public static string Str(IDictionary<string, object?> row, string key) => Convert.ToString(row.TryGetValue(key, out var v) ? v : null) ?? "";
}
