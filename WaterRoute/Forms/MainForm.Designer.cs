using WaterRoute.Infrastructure;
using WaterRoute.Models;

namespace WaterRoute.Forms;

partial class MainForm
{
    private Panel sidePanel = null!;
    private Label logoLabel = null!;
    private Label cityLabel = null!;
    private FlowLayoutPanel navigationPanel = null!;
    private Panel topPanel = null!;
    private Label roleLabel = null!;
    private Label nameLabel = null!;
    private Button logoutButton = null!;
    private Button notificationsButton = null!;
    private Button offlineButton = null!;
    private Button profileButton = null!;
    private Label userLabel = null!;
    private ContextMenuStrip profileMenu = null!;
    private Panel contentPanel = null!;

    private void InitializeComponent()
    {
        sidePanel = new Panel();
        logoLabel = UITheme.CreateLabel("WaterRoute", 21F, FontStyle.Bold, Color.White);
        cityLabel = UITheme.CreateLabel("Санкт-Петербург", 9F, FontStyle.Regular, Color.FromArgb(148, 163, 184));
        navigationPanel = new FlowLayoutPanel();
        topPanel = new Panel();
        roleLabel = UITheme.CreateLabel("Роль", 11F, FontStyle.Bold, Color.White);
        nameLabel = UITheme.CreateLabel("Пользователь", 9F, FontStyle.Regular, Color.FromArgb(219, 234, 254));
        userLabel = UITheme.CreateLabel("Пользователь", 10.5F, FontStyle.Regular, Color.White);
        logoutButton = UITheme.CreateButton("Выйти", true, 100);
        notificationsButton = UITheme.CreateButton("Уведомления", false, 130);
        offlineButton = UITheme.CreateButton("Офлайн-режим", false, 140);
        profileButton = UITheme.CreateButton("Профиль ▾", false, 115);
        profileMenu = new ContextMenuStrip();
        contentPanel = new Panel();
        sidePanel.SuspendLayout();
        topPanel.SuspendLayout();
        SuspendLayout();
        // sidePanel
        sidePanel.BackColor = UITheme.Navigation;
        sidePanel.Controls.Add(navigationPanel);
        sidePanel.Controls.Add(logoLabel);
        sidePanel.Controls.Add(cityLabel);
        sidePanel.Dock = DockStyle.Left;
        sidePanel.Width = 228;
        // logoLabel / cityLabel
        logoLabel.Location = new Point(22, 22);
        cityLabel.Location = new Point(24, 62);
        // navigationPanel
        navigationPanel.AutoScroll = true;
        navigationPanel.BackColor = UITheme.Navigation;
        navigationPanel.Dock = DockStyle.Fill;
        navigationPanel.FlowDirection = FlowDirection.TopDown;
        navigationPanel.Padding = new Padding(12, 105, 12, 12);
        navigationPanel.WrapContents = false;
        AddNavigationButtons();
        // topPanel: синяя шапка — слева роль, справа «имя (роль)», профиль, уведомления и красная кнопка «Выйти»
        topPanel.BackColor = UITheme.Primary;
        topPanel.Dock = DockStyle.Top;
        topPanel.Height = 66;

        var headerLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = UITheme.Primary, Padding = new Padding(22, 0, 16, 0) };
        headerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        headerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        headerLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var titleFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = UITheme.Primary, Padding = new Padding(0, 12, 0, 0) };
        roleLabel.Margin = new Padding(0, 0, 0, 0);
        nameLabel.Margin = new Padding(0, 2, 0, 0);
        titleFlow.Controls.Add(roleLabel);
        titleFlow.Controls.Add(nameLabel);

        var actionsFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, WrapContents = false,
            BackColor = UITheme.Primary, Padding = new Padding(0, 13, 0, 0)
        };
        // Красная кнопка «Выйти» — самая правая; возвращает на экран входа
        logoutButton.BackColor = Color.FromArgb(220, 38, 38);
        logoutButton.ForeColor = Color.White;
        logoutButton.FlatAppearance.BorderSize = 0;
        logoutButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(185, 28, 28);
        logoutButton.Margin = new Padding(10, 0, 0, 0);
        logoutButton.Click += logoutButton_Click;
        profileButton.Margin = new Padding(8, 0, 0, 0);
        profileButton.Click += (_, _) => profileMenu.Show(profileButton, new Point(0, profileButton.Height));
        notificationsButton.Margin = new Padding(8, 0, 0, 0);
        notificationsButton.Click += notificationsButton_Click;
        offlineButton.Margin = new Padding(8, 0, 0, 0);
        offlineButton.Click += offlineButton_Click;
        userLabel.Margin = new Padding(0, 8, 14, 0);
        actionsFlow.Controls.Add(logoutButton);
        actionsFlow.Controls.Add(profileButton);
        actionsFlow.Controls.Add(notificationsButton);
        actionsFlow.Controls.Add(offlineButton);
        actionsFlow.Controls.Add(userLabel);

        headerLayout.Controls.Add(titleFlow, 0, 0);
        headerLayout.Controls.Add(actionsFlow, 1, 0);
        topPanel.Controls.Add(headerLayout);
        // contentPanel
        contentPanel.BackColor = UITheme.Canvas;
        contentPanel.Dock = DockStyle.Fill;
        // MainForm
        AutoScaleMode = AutoScaleMode.Font;
        BackColor = UITheme.Canvas;
        ClientSize = new Size(1440, 900);
        Controls.Add(contentPanel);
        Controls.Add(topPanel);
        Controls.Add(sidePanel);
        Font = UITheme.BodyFont();
        KeyPreview = true;
        MinimumSize = new Size(1180, 720);
        Name = "MainForm";
        StartPosition = FormStartPosition.CenterScreen;
        Text = "WaterRoute";
        Shown += MainForm_Shown;
        sidePanel.ResumeLayout(false);
        sidePanel.PerformLayout();
        topPanel.ResumeLayout(false);
        topPanel.PerformLayout();
        ResumeLayout(false);
    }

    private void AddNavigationButtons()
    {
        navigationPanel.Controls.Add(CreateNavigationButton("Главная", PageId.Dashboard));
        navigationPanel.Controls.Add(CreateNavigationButton("Пользователи", PageId.Users));
        navigationPanel.Controls.Add(CreateNavigationButton("Справочники", PageId.Directories));
        navigationPanel.Controls.Add(CreateNavigationButton("Клиенты", PageId.Clients));
        navigationPanel.Controls.Add(CreateNavigationButton("Каталог и корзина", PageId.Catalog));
        navigationPanel.Controls.Add(CreateNavigationButton("Заказы", PageId.Orders));
        navigationPanel.Controls.Add(CreateNavigationButton("Маршруты", PageId.Routes));
        navigationPanel.Controls.Add(CreateNavigationButton("Склад", PageId.Stock));
        navigationPanel.Controls.Add(CreateNavigationButton("Возвратная тара", PageId.Containers));
        navigationPanel.Controls.Add(CreateNavigationButton("Проблемы", PageId.Problems));
        navigationPanel.Controls.Add(CreateNavigationButton("Отзывы", PageId.Reviews));
        navigationPanel.Controls.Add(CreateNavigationButton("Чаты", PageId.Chat));
        navigationPanel.Controls.Add(CreateNavigationButton("Отчёты", PageId.Reports));
        navigationPanel.Controls.Add(CreateNavigationButton("Календарь", PageId.Calendar));
        navigationPanel.Controls.Add(CreateNavigationButton("Монитор", PageId.Monitor));
        navigationPanel.Controls.Add(CreateNavigationButton("Импорт CSV", PageId.Import));
        navigationPanel.Controls.Add(CreateNavigationButton("Уведомления", PageId.Notifications));
        navigationPanel.Controls.Add(CreateNavigationButton("Карта", PageId.Map));
        navigationPanel.Controls.Add(CreateNavigationButton("Профиль и адреса", PageId.Profile));
    }

    private Button CreateNavigationButton(string text, PageId pageId)
    {
        var button = new Button
        {
            Text = text,
            Tag = pageId,
            Width = 196,
            Height = 44,
            Margin = new Padding(0, 0, 0, 4),
            Padding = new Padding(14, 0, 6, 0),
            TextAlign = ContentAlignment.MiddleLeft,
            FlatStyle = FlatStyle.Flat,
            BackColor = UITheme.Navigation,
            ForeColor = Color.FromArgb(226, 232, 240),
            Font = UITheme.BodyFont(10F),
            Cursor = Cursors.Hand
        };
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = UITheme.NavigationActive;
        button.Click += navigationButton_Click;
        return button;
    }
}
