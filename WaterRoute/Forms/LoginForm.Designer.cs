#if NET10_0_OR_GREATER
#nullable enable
#endif

using WaterRoute.Infrastructure;
using WaterRoute.Models;

namespace WaterRoute.Forms;

partial class LoginForm
{
    private System.ComponentModel.IContainer? components = null;

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            components?.Dispose();
        base.Dispose(disposing);
    }

    private Panel brandPanel = null!;
    private TableLayoutPanel brandLayout = null!;
    private Label brandTitleLabel = null!;
    private Label brandSubtitleLabel = null!;
    private Label brandDescriptionLabel = null!;
    private Label versionLabel = null!;
    private Panel loginPanel = null!;
    private TableLayoutPanel loginRoot = null!;
    private TableLayoutPanel loginCard = null!;
    private Label titleLabel = null!;
    private Label subtitleLabel = null!;
    private Label emailLabel = null!;
    private TextBox emailTextBox = null!;
    private Label passwordLabel = null!;
    private TextBox passwordTextBox = null!;
    private CheckBox rememberCheckBox = null!;
    private Button loginButton = null!;
    private Button registerButton = null!;
    private Panel dividerPanel = null!;
    private Label demoTitleLabel = null!;
    private Label demoHintLabel = null!;
    private ComboBox roleComboBox = null!;
    private Button demoButton = null!;

    private void InitializeComponent()
    {
        brandPanel = new Panel();
        brandLayout = new TableLayoutPanel();
        brandTitleLabel = new Label();
        brandSubtitleLabel = new Label();
        brandDescriptionLabel = new Label();
        versionLabel = new Label();
        loginPanel = new Panel();
        loginRoot = new TableLayoutPanel();
        loginCard = new TableLayoutPanel();
        titleLabel = new Label();
        subtitleLabel = new Label();
        emailLabel = new Label();
        emailTextBox = new TextBox();
        passwordLabel = new Label();
        passwordTextBox = new TextBox();
        rememberCheckBox = new CheckBox();
        loginButton = new Button();
        registerButton = new Button();
        dividerPanel = new Panel();
        demoTitleLabel = new Label();
        demoHintLabel = new Label();
        roleComboBox = new ComboBox();
        demoButton = new Button();
        brandPanel.SuspendLayout();
        loginPanel.SuspendLayout();
        loginRoot.SuspendLayout();
        loginCard.SuspendLayout();
        SuspendLayout();

        // ---------------- левая брендовая панель ----------------
        brandPanel.BackColor = Color.FromArgb(24, 39, 65);
        brandPanel.Dock = DockStyle.Left;
        brandPanel.Name = "brandPanel";
        brandPanel.Size = new Size(340, 700);
        brandPanel.TabIndex = 1;

        brandLayout.Dock = DockStyle.Fill;
        brandLayout.ColumnCount = 1;
        brandLayout.RowCount = 3;
        brandLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        brandLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 45F));
        brandLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 55F));
        brandLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        brandLayout.Padding = new Padding(36, 0, 32, 24);

        brandTitleLabel.AutoSize = true;
        brandTitleLabel.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
        brandTitleLabel.Font = new Font("Segoe UI", 28F, FontStyle.Bold);
        brandTitleLabel.ForeColor = Color.White;
        brandTitleLabel.Margin = new Padding(0, 0, 0, 4);
        brandTitleLabel.Name = "brandTitleLabel";
        brandTitleLabel.Text = "WaterRoute";

        brandSubtitleLabel.AutoSize = true;
        brandSubtitleLabel.Anchor = AnchorStyles.Left | AnchorStyles.Top;
        brandSubtitleLabel.Font = new Font("Segoe UI", 13F);
        brandSubtitleLabel.ForeColor = Color.FromArgb(191, 219, 254);
        brandSubtitleLabel.Margin = new Padding(0, 0, 0, 18);
        brandSubtitleLabel.Name = "brandSubtitleLabel";
        brandSubtitleLabel.Text = "Доставка питьевой воды";

        brandDescriptionLabel.AutoSize = true;
        brandDescriptionLabel.Anchor = AnchorStyles.Left | AnchorStyles.Top;
        brandDescriptionLabel.Font = new Font("Segoe UI", 10.5F);
        brandDescriptionLabel.ForeColor = Color.FromArgb(203, 213, 225);
        brandDescriptionLabel.MaximumSize = new Size(300, 0);
        brandDescriptionLabel.Name = "brandDescriptionLabel";
        brandDescriptionLabel.Text = "Заказы, склады, маршруты и доставка в одной информационной системе.\r\n\r\nСанкт-Петербург";

        versionLabel.AutoSize = true;
        versionLabel.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
        versionLabel.Font = new Font("Segoe UI", 8.5F);
        versionLabel.ForeColor = Color.FromArgb(148, 163, 184);
        versionLabel.Name = "versionLabel";
        versionLabel.Text = "Учебный проект · .NET 10 · WinForms";

        brandLayout.Controls.Add(brandDescriptionLabel, 0, 1);
        brandLayout.Controls.Add(versionLabel, 0, 2);
        // заголовок и подзаголовок — в одной ячейке, друг под другом
        var brandStack = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false,
            AutoSize = true, Anchor = AnchorStyles.Left | AnchorStyles.Bottom, Margin = new Padding(0)
        };
        brandStack.Controls.Add(brandTitleLabel);
        brandStack.Controls.Add(brandSubtitleLabel);
        brandLayout.Controls.Add(brandStack, 0, 0);
        brandPanel.Controls.Add(brandLayout);

        // ---------------- правая панель входа ----------------
        loginPanel.BackColor = Color.White;
        loginPanel.Dock = DockStyle.Fill;
        loginPanel.Name = "loginPanel";
        loginPanel.TabIndex = 0;

        loginRoot.Dock = DockStyle.Fill;
        loginRoot.ColumnCount = 3;
        loginRoot.RowCount = 1;
        loginRoot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 6F));
        loginRoot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 88F));
        loginRoot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 6F));
        loginRoot.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        loginCard.Dock = DockStyle.Fill;
        loginCard.AutoSize = false;
        loginCard.ColumnCount = 1;
        loginCard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        loginCard.Padding = new Padding(0, 28, 0, 0);

        titleLabel.AutoSize = true;
        titleLabel.Font = new Font("Segoe UI", 24F, FontStyle.Bold);
        titleLabel.ForeColor = Color.FromArgb(30, 41, 59);
        titleLabel.Margin = new Padding(0, 0, 0, 4);
        titleLabel.Name = "titleLabel";
        titleLabel.Text = "Вход в систему";

        subtitleLabel.AutoSize = true;
        subtitleLabel.Font = new Font("Segoe UI", 10F);
        subtitleLabel.ForeColor = Color.FromArgb(100, 116, 139);
        subtitleLabel.Margin = new Padding(0, 0, 0, 26);
        subtitleLabel.Name = "subtitleLabel";
        subtitleLabel.Text = "Введите данные учётной записи, чтобы продолжить";

        emailLabel.AutoSize = true;
        emailLabel.Font = new Font("Segoe UI", 9.5F);
        emailLabel.ForeColor = Color.FromArgb(100, 116, 139);
        emailLabel.Margin = new Padding(0, 0, 0, 6);
        emailLabel.Name = "emailLabel";
        emailLabel.Text = "E-mail";

        emailTextBox.Dock = DockStyle.Fill;
        emailTextBox.BorderStyle = BorderStyle.FixedSingle;
        emailTextBox.Font = new Font("Segoe UI", 11.5F);
        emailTextBox.Margin = new Padding(0, 0, 0, 18);
        emailTextBox.Name = "emailTextBox";
        emailTextBox.AccessibleName = "E-mail";
        emailTextBox.PlaceholderText = "name@example.ru";
        emailTextBox.Size = new Size(460, 30);
        emailTextBox.TabIndex = 0;

        passwordLabel.AutoSize = true;
        passwordLabel.Font = new Font("Segoe UI", 9.5F);
        passwordLabel.ForeColor = Color.FromArgb(100, 116, 139);
        passwordLabel.Margin = new Padding(0, 0, 0, 6);
        passwordLabel.Name = "passwordLabel";
        passwordLabel.Text = "Пароль";

        passwordTextBox.Dock = DockStyle.Fill;
        passwordTextBox.BorderStyle = BorderStyle.FixedSingle;
        passwordTextBox.Font = new Font("Segoe UI", 11.5F);
        passwordTextBox.Margin = new Padding(0, 0, 0, 10);
        passwordTextBox.Name = "passwordTextBox";
        passwordTextBox.AccessibleName = "Пароль";
        passwordTextBox.PlaceholderText = "Введите пароль";
        passwordTextBox.Size = new Size(460, 30);
        passwordTextBox.TabIndex = 1;
        passwordTextBox.UseSystemPasswordChar = true;

        rememberCheckBox.AutoSize = true;
        rememberCheckBox.Font = new Font("Segoe UI", 9F);
        rememberCheckBox.ForeColor = Color.FromArgb(100, 116, 139);
        rememberCheckBox.Margin = new Padding(0, 0, 0, 18);
        rememberCheckBox.Name = "rememberCheckBox";
        rememberCheckBox.Text = "Запомнить меня и входить автоматически";
        rememberCheckBox.Visible = false;
        rememberCheckBox.Checked = true;

        var buttonsRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, AutoSize = true, WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0, 0, 0, 22)
        };
        loginButton.Name = "loginButton";
        loginButton.Size = new Size(170, 44);
        loginButton.Margin = new Padding(0, 0, 12, 0);
        loginButton.TabIndex = 2;
        loginButton.Click += loginButton_Click;
        registerButton.Name = "registerButton";
        registerButton.Size = new Size(190, 44);
        registerButton.TabIndex = 3;
        registerButton.Click += registerButton_Click;
        buttonsRow.Controls.Add(loginButton);
        buttonsRow.Controls.Add(registerButton);

        dividerPanel.BackColor = Color.FromArgb(226, 232, 240);
        dividerPanel.Dock = DockStyle.Top;
        dividerPanel.Height = 1;
        dividerPanel.Margin = new Padding(0, 0, 0, 22);
        dividerPanel.Name = "dividerPanel";

        demoTitleLabel.AutoSize = true;
        demoTitleLabel.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
        demoTitleLabel.ForeColor = Color.FromArgb(30, 41, 59);
        demoTitleLabel.Margin = new Padding(0, 0, 0, 4);
        demoTitleLabel.Name = "demoTitleLabel";
        demoTitleLabel.Text = "Просмотр UI-каркаса";

        demoHintLabel.AutoSize = true;
        demoHintLabel.Font = new Font("Segoe UI", 9F);
        demoHintLabel.ForeColor = Color.FromArgb(100, 116, 139);
        demoHintLabel.Margin = new Padding(0, 0, 0, 10);
        demoHintLabel.MaximumSize = new Size(460, 0);
        demoHintLabel.Name = "demoHintLabel";
        demoHintLabel.Text = "Откройте приложение от имени выбранной роли без подключения к БД.";

        var demoRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, AutoSize = true, WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0)
        };
        roleComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        roleComboBox.Font = new Font("Segoe UI", 10F);
        roleComboBox.Margin = new Padding(0, 4, 12, 0);
        roleComboBox.Name = "roleComboBox";
        roleComboBox.Size = new Size(240, 28);
        roleComboBox.TabIndex = 4;
        demoButton.Name = "demoButton";
        demoButton.Size = new Size(170, 40);
        demoButton.TabIndex = 5;
        demoButton.Click += demoButton_Click;
        demoRow.Controls.Add(roleComboBox);
        demoRow.Controls.Add(demoButton);

        loginCard.Controls.Add(titleLabel, 0, 0);
        loginCard.Controls.Add(subtitleLabel, 0, 1);
        loginCard.Controls.Add(emailLabel, 0, 2);
        loginCard.Controls.Add(emailTextBox, 0, 3);
        loginCard.Controls.Add(passwordLabel, 0, 4);
        loginCard.Controls.Add(passwordTextBox, 0, 5);
        loginCard.Controls.Add(rememberCheckBox, 0, 6);
        loginCard.Controls.Add(buttonsRow, 0, 7);
        loginCard.Controls.Add(dividerPanel, 0, 8);
        loginCard.Controls.Add(demoTitleLabel, 0, 9);
        loginCard.Controls.Add(demoHintLabel, 0, 10);
        loginCard.Controls.Add(demoRow, 0, 11);
        loginCard.RowCount = 12;
        loginCard.RowStyles.Clear();
        for (var i = 0; i < 11; i++) loginCard.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        loginCard.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        loginCard.RowCount = 13;

        loginRoot.Controls.Add(loginCard, 1, 0);
        loginPanel.Controls.Add(loginRoot);

        // ---------------- форма ----------------
        AcceptButton = loginButton;
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        BackColor = Color.White;
        ClientSize = new Size(1000, 660);
        Controls.Add(loginPanel);
        Controls.Add(brandPanel);
        Font = new Font("Segoe UI", 9.5F);
        MinimumSize = new Size(880, 620);
        Name = "LoginForm";
        StartPosition = FormStartPosition.CenterScreen;
        Text = "WaterRoute — вход в систему";

        brandPanel.ResumeLayout(false);
        brandPanel.PerformLayout();
        loginPanel.ResumeLayout(false);
        loginRoot.ResumeLayout(false);
        loginRoot.PerformLayout();
        loginCard.ResumeLayout(false);
        loginCard.PerformLayout();
        ResumeLayout(false);
    }

    private static void ConfigureButton(Button button, string text, bool primary)
    {
        button.Text = text;
        button.BackColor = primary ? UITheme.Primary : UITheme.Surface;
        button.ForeColor = primary ? Color.White : UITheme.Text;
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderColor = primary ? UITheme.Primary : UITheme.Border;
        button.FlatAppearance.BorderSize = 1;
        button.FlatAppearance.MouseOverBackColor = primary ? UITheme.PrimaryDark : UITheme.PrimarySoft;
        button.Font = UITheme.BodyFont(10F, primary ? FontStyle.Bold : FontStyle.Regular);
        button.Cursor = Cursors.Hand;
    }
}




