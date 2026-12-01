using WaterRoute.Infrastructure;

namespace WaterRoute.Controls;

public enum FieldKind { Text, Multiline, Password, Integer, Decimal, Date, Time, Check, Combo }

public sealed record Option(string Text, string Value)
{
    public override string ToString() => Text;
}

public sealed class FieldDef
{
    public required string Key { get; init; }
    public required string Label { get; init; }
    public FieldKind Kind { get; init; } = FieldKind.Text;
    public bool Required { get; init; }
    public object? Value { get; init; }
    public decimal Min { get; init; }
    public decimal Max { get; init; } = 1_000_000;
    public int DecimalPlaces { get; init; }
    public IReadOnlyList<Option>? Options { get; init; }
    public string Placeholder { get; init; } = "";
}

/// <summary>Универсальная форма ввода: описываем поля — получаем словарь значений.</summary>
public sealed class FieldsDialog : Form
{
    private readonly List<(FieldDef Def, Control Control)> _controls = new();
    private readonly Func<Dictionary<string, object?>, string?>? _validate;
    public Dictionary<string, object?> Result { get; private set; } = new();

    private FieldsDialog(string title, string? subtitle, IEnumerable<FieldDef> fields,
        Func<Dictionary<string, object?>, string?>? validate, string okText, int width)
    {
        _validate = validate;
        Text = title;
        Font = UITheme.BodyFont();
        BackColor = UITheme.Canvas;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;

        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2, Padding = new Padding(20, 12, 20, 4), BackColor = UITheme.Canvas
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        foreach (var def in fields)
        {
            var control = CreateControl(def);
            var label = UITheme.CreateLabel(def.Label + (def.Required ? " *" : ""), 9.5F, FontStyle.Regular, UITheme.TextMuted);
            label.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            label.Margin = new Padding(0, 9, 10, 6);
            control.Dock = DockStyle.Fill;
            control.Margin = new Padding(0, 4, 0, 8);
            var row = table.RowCount++;
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.Controls.Add(label, 0, row);
            table.Controls.Add(control, 1, row);
            _controls.Add((def, control));
        }

        // Ширина кнопки зависит от текста: «Отменить заказ» в 130 px обрезалось до «Отменить».
        var okButton = UITheme.CreateButton(okText, true, Math.Max(130, okText.Length * 10 + 34));
        var cancelButton = UITheme.CreateButton("Отмена", false, 110);
        okButton.Click += OkClicked;
        cancelButton.DialogResult = DialogResult.Cancel;
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom, Height = 62, FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(20, 12, 20, 0), BackColor = UITheme.Canvas
        };
        buttons.Controls.Add(cancelButton);
        buttons.Controls.Add(okButton);
        AcceptButton = okButton;
        CancelButton = cancelButton;

        var panel = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = UITheme.Canvas };
        panel.Controls.Add(table);
        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            var hint = UITheme.CreateLabel(subtitle, 9.5F, FontStyle.Regular, UITheme.TextMuted);
            hint.Dock = DockStyle.Top;
            hint.AutoSize = false;
            hint.Height = 44;
            hint.Padding = new Padding(20, 12, 20, 0);
            panel.Controls.Add(hint);
            panel.Controls.SetChildIndex(hint, 0);
        }
        Controls.Add(panel);
        Controls.Add(buttons);

        var estimated = 150 + _controls.Sum(c => c.Def.Kind == FieldKind.Multiline ? 112 : 52) + (string.IsNullOrWhiteSpace(subtitle) ? 0 : 44);
        ClientSize = new Size(width, Math.Min(estimated, 720));
    }

    private static Control CreateControl(FieldDef def)
    {
        switch (def.Kind)
        {
            case FieldKind.Multiline:
            {
                var box = UITheme.CreateTextBox(def.Placeholder, true);
                box.Height = 90;
                box.ScrollBars = ScrollBars.Vertical;
                box.Text = Convert.ToString(def.Value) ?? "";
                return box;
            }
            case FieldKind.Password:
            {
                var box = UITheme.CreateTextBox(def.Placeholder);
                box.UseSystemPasswordChar = true;
                return box;
            }
            case FieldKind.Integer:
            case FieldKind.Decimal:
            {
                var num = new NumericUpDown
                {
                    Minimum = def.Min, Maximum = def.Max, Font = UITheme.BodyFont(),
                    DecimalPlaces = def.Kind == FieldKind.Decimal ? Math.Max(def.DecimalPlaces, 2) : 0
                };
                var initial = def.Value == null ? def.Min : Convert.ToDecimal(def.Value);
                num.Value = Math.Min(num.Maximum, Math.Max(num.Minimum, initial));
                return num;
            }
            case FieldKind.Date:
            {
                var picker = new DateTimePicker { Format = DateTimePickerFormat.Short, Font = UITheme.BodyFont() };
                picker.Value = def.Value is DateTime d ? d : DateTime.Today;
                return picker;
            }
            case FieldKind.Time:
            {
                var picker = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "HH:mm", ShowUpDown = true, Font = UITheme.BodyFont() };
                var t = def.Value is TimeSpan ts ? ts : new TimeSpan(9, 0, 0);
                picker.Value = DateTime.Today.Add(t);
                return picker;
            }
            case FieldKind.Check:
                return new CheckBox { Checked = def.Value is bool b && b, Text = def.Placeholder, AutoSize = true, Font = UITheme.BodyFont() };
            case FieldKind.Combo:
            {
                var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont() };
                foreach (var option in def.Options ?? []) combo.Items.Add(option);
                var current = Convert.ToString(def.Value);
                var selected = combo.Items.Cast<Option>().FirstOrDefault(o => o.Value == current);
                if (selected != null) combo.SelectedItem = selected;
                else if (combo.Items.Count > 0) combo.SelectedIndex = 0;
                return combo;
            }
            default:
            {
                var box = UITheme.CreateTextBox(def.Placeholder);
                box.Text = Convert.ToString(def.Value) ?? "";
                return box;
            }
        }
    }

    private object? ReadValue(FieldDef def, Control control) => def.Kind switch
    {
        FieldKind.Integer => (int)((NumericUpDown)control).Value,
        FieldKind.Decimal => ((NumericUpDown)control).Value,
        FieldKind.Date => ((DateTimePicker)control).Value.Date,
        FieldKind.Time => ((DateTimePicker)control).Value.TimeOfDay,
        FieldKind.Check => ((CheckBox)control).Checked,
        FieldKind.Combo => (((ComboBox)control).SelectedItem as Option)?.Value,
        FieldKind.Password => ((TextBox)control).Text,
        _ => string.IsNullOrWhiteSpace(((TextBox)control).Text) ? null : ((TextBox)control).Text.Trim()
    };

    private void OkClicked(object? sender, EventArgs e)
    {
        var result = new Dictionary<string, object?>();
        foreach (var (def, control) in _controls)
        {
            var value = ReadValue(def, control);
            if (def.Required && (value == null || (value is string s && s.Length == 0)))
            {
                UiErrors.Warn($"Заполните поле «{def.Label}».", this);
                control.Focus();
                return;
            }
            result[def.Key] = value;
        }

        var error = _validate?.Invoke(result);
        if (error != null)
        {
            UiErrors.Warn(error, this);
            return;
        }

        Result = result;
        DialogResult = DialogResult.OK;
        Close();
    }

    /// <summary>Показывает диалог. Возвращает null, если пользователь отказался.</summary>
    public static Dictionary<string, object?>? Ask(IWin32Window? owner, string title, IEnumerable<FieldDef> fields,
        string? subtitle = null, Func<Dictionary<string, object?>, string?>? validate = null,
        string okText = "Сохранить", int width = 560)
    {
        using var dialog = new FieldsDialog(title, subtitle, fields, validate, okText, width);
        return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.Result : null;
    }
}

/// <summary>Окно с текстом (карточка заказа, история, долг по таре).</summary>
public static class TextDialog
{
    public static void Show(IWin32Window? owner, string title, string text)
    {
        using var form = new Form
        {
            Text = title, Size = new Size(720, 560), StartPosition = FormStartPosition.CenterParent,
            Font = UITheme.BodyFont(), BackColor = UITheme.Canvas, MinimizeBox = false, ShowInTaskbar = false
        };
        var box = new TextBox
        {
            Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill,
            Font = new Font("Consolas", 10F), Text = text, BackColor = UITheme.Surface, BorderStyle = BorderStyle.None
        };
        var close = UITheme.CreateButton("Закрыть", true, 120);
        close.DialogResult = DialogResult.OK;
        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 58, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(16, 10, 16, 0) };
        bottom.Controls.Add(close);
        form.Controls.Add(box);
        form.Controls.Add(bottom);
        form.AcceptButton = close;
        form.CancelButton = close;
        form.ShowDialog(owner);
    }
}
