using System.ComponentModel;
using System.Drawing;
using ExpressTracking.Shared;

namespace ExpressTracking.Client;

// 系统主界面。它负责展示 WinForms 页面、收集用户输入，并通过 TrackingTcpClient 调用服务端。
// 注意：真正的数据保存和业务规则在服务端/数据层，客户端只做界面和请求发送。
public sealed class MainForm : Form
{
    // 当前登录会话，包含用户名和角色。角色会影响哪些功能页可以操作。
    private readonly SessionInfo _session;

    // TCP 客户端封装，所有“录入、更新、查询、统计”请求都通过它发送到服务端。
    private readonly TrackingTcpClient _client = new();

    // 用于刷新左侧时间显示，让界面看起来更像正在运行的业务系统。
    private readonly System.Windows.Forms.Timer _clockTimer = new() { Interval = 1000 };

    private readonly Label _clockLabel = new();
    private readonly Label _summaryLabel = new();
    private readonly Label _connectionLabel = new();
    private readonly Button _connectButton = new();

    private readonly TextBox _hostBox = new();
    private readonly TextBox _portBox = new();

    private readonly TabControl _tabs = new();
    private readonly TabPage _entryTab = new("快递录入");
    private readonly TabPage _nodeTab = new("节点更新");
    private readonly TabPage _queryTab = new("用户查询");
    private readonly TabPage _recordTab = new("物流记录");

    private readonly TextBox _trackingCreate = new();
    private readonly TextBox _senderName = new();
    private readonly TextBox _senderPhone = new();
    private readonly TextBox _receiverName = new();
    private readonly TextBox _receiverPhone = new();
    private readonly TextBox _origin = new();
    private readonly TextBox _destination = new();
    private readonly TextBox _remark = new();

    private readonly TextBox _nodeTracking = new();
    private readonly TextBox _nodeName = new();
    private readonly TextBox _operatorName = new();
    private readonly TextBox _nodeDetail = new();

    private readonly TextBox _queryTracking = new();
    private readonly RichTextBox _querySummary = new();
    private readonly DataGridView _nodeGrid = new();

    private readonly TextBox _recordTracking = new();
    private readonly DataGridView _recordGrid = new();

    public MainForm(SessionInfo session)
    {
        _session = session;
        Text = "ExpressTracking | 快递物流跟踪系统";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1680, 980);
        WindowState = FormWindowState.Maximized;
        BackColor = Color.FromArgb(243, 246, 251);
        Font = new Font("Microsoft YaHei UI", 10F);
        AutoScaleMode = AutoScaleMode.Dpi;

        // 构建界面、套用角色权限并启动时钟。WinForms 代码通常先创建控件，再绑定事件。
        BuildUi();
        ApplyRole();
        UpdateClock();
        _clockTimer.Tick += (_, _) => UpdateClock();
        _clockTimer.Start();
    }

    protected override async void OnFormClosing(FormClosingEventArgs e)
    {
        // 窗口关闭时主动释放 TCP 连接，避免服务端还保留已经无用的客户端连接。
        await _client.DisposeAsync();
        base.OnFormClosing(e);
    }

    private void BuildUi()
    {
        // 根布局分为两行：顶部连接/用户信息区域，下面是侧边栏和业务 Tab 区域。
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 176));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        root.Controls.Add(BuildHeader(), 0, 0);
        root.Controls.Add(BuildBody(), 0, 1);
        Controls.Add(root);
    }

    private Control BuildHeader()
    {
        // 顶部深色区域包含系统标题、当前用户、服务器地址端口和连接按钮。
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(28, 20, 28, 20),
            BackColor = Color.FromArgb(24, 41, 72)
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 74));

        var top = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));

        top.Controls.Add(new Label
        {
            Text = "快递物流跟踪系统",
            Dock = DockStyle.Fill,
            ForeColor = Color.White,
            Font = new Font("Microsoft YaHei UI", 22F, FontStyle.Bold),
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);

        top.Controls.Add(new Label
        {
            Text = $"用户：{_session.UserName}    角色：{RoleText(_session.Role)}",
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(205, 217, 237),
            Font = new Font("Microsoft YaHei UI", 10.5F),
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleRight
        }, 1, 0);

        var connRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 8,
            RowCount = 1,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        connRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 72));
        connRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
        connRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 72));
        connRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        connRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 72));
        connRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180));
        connRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        connRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180));

        connRow.Controls.Add(MakeHeaderLabel("主机"), 0, 0);
        _hostBox.Text = "127.0.0.1";
        PrepareInput(_hostBox);
        connRow.Controls.Add(_hostBox, 1, 0);

        connRow.Controls.Add(MakeHeaderLabel("端口"), 2, 0);
        _portBox.Text = "9000";
        PrepareInput(_portBox);
        connRow.Controls.Add(_portBox, 3, 0);

        connRow.Controls.Add(MakeHeaderLabel("状态"), 4, 0);
        _connectionLabel.Text = "未连接";
        _connectionLabel.Dock = DockStyle.Fill;
        _connectionLabel.ForeColor = Color.FromArgb(255, 225, 130);
        _connectionLabel.TextAlign = ContentAlignment.MiddleLeft;
        _connectionLabel.AutoSize = false;
        connRow.Controls.Add(_connectionLabel, 5, 0);

        _connectButton.Text = "连接服务器";
        _connectButton.Dock = DockStyle.Fill;
        _connectButton.FlatStyle = FlatStyle.Flat;
        _connectButton.FlatAppearance.BorderSize = 0;
        _connectButton.BackColor = Color.FromArgb(31, 111, 235);
        _connectButton.ForeColor = Color.White;
        _connectButton.Click += async (_, _) => await ToggleConnectionAsync();
        connRow.Controls.Add(_connectButton, 7, 0);

        layout.Controls.Add(top, 0, 0);
        layout.Controls.Add(connRow, 0, 1);
        panel.Controls.Add(layout);
        return panel;
    }

    private Control BuildBody()
    {
        // 主体区域左边显示系统概览和时间，右边显示四个业务功能页。
        var body = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 300));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        body.Controls.Add(BuildSidebar(), 0, 0);
        body.Controls.Add(BuildTabs(), 1, 0);
        return body;
    }

    private Control BuildSidebar()
    {
        // 侧边栏只展示运行状态，不放业务输入项，避免和主功能区混在一起。
        var sidebar = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(22),
            BackColor = Color.White
        };

        _summaryLabel.Dock = DockStyle.Fill;
        _summaryLabel.Padding = new Padding(18);
        _summaryLabel.BackColor = Color.FromArgb(248, 250, 252);
        _summaryLabel.ForeColor = Color.FromArgb(38, 47, 72);
        _summaryLabel.Font = new Font("Microsoft YaHei UI", 10F);
        _summaryLabel.AutoSize = false;
        _summaryLabel.Text = "系统概览\r\n\r\n当前未连接服务器。";

        var clockPanel = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 86,
            BackColor = Color.FromArgb(241, 245, 249),
            Margin = new Padding(0, 18, 0, 0)
        };
        _clockLabel.Dock = DockStyle.Fill;
        _clockLabel.TextAlign = ContentAlignment.MiddleCenter;
        _clockLabel.ForeColor = Color.FromArgb(84, 93, 122);
        _clockLabel.Font = new Font("Microsoft YaHei UI", 10F);
        _clockLabel.AutoSize = false;
        clockPanel.Controls.Add(_clockLabel);

        sidebar.Controls.Add(_summaryLabel);
        sidebar.Controls.Add(clockPanel);
        return sidebar;
    }

    private Control BuildTabs()
    {
        // 四个页签分别对应：快递录入、节点更新、快递查询、操作记录。
        _tabs.Dock = DockStyle.Fill;
        _tabs.Font = new Font("Microsoft YaHei UI", 10F);
        _tabs.Padding = new Point(18, 8);
        _tabs.TabPages.Add(_entryTab);
        _tabs.TabPages.Add(_nodeTab);
        _tabs.TabPages.Add(_queryTab);
        _tabs.TabPages.Add(_recordTab);

        BuildEntryTab();
        BuildNodeTab();
        BuildQueryTab();
        BuildRecordTab();
        return _tabs;
    }

    private void BuildEntryTab()
    {
        // 快递录入页：收集一张新运单的基础信息，提交后调用 CreateShipment。
        var grid = CreateFormGrid(4, 5);
        AddField(grid, 0, 0, "运单号", _trackingCreate);
        AddField(grid, 1, 0, "发件人", _senderName);
        AddField(grid, 2, 0, "发件电话", _senderPhone);
        AddField(grid, 3, 0, "收件人", _receiverName);
        AddField(grid, 0, 1, "收件电话", _receiverPhone);
        AddField(grid, 1, 1, "始发地", _origin);
        AddField(grid, 2, 1, "目的地", _destination);
        AddField(grid, 3, 1, "备注", _remark);

        var actions = CreateActionBar();
        actions.Controls.Add(CreatePrimaryButton("提交录入", async (_, _) => await CreateShipmentAsync()));
        actions.Controls.Add(CreateSecondaryButton("清空", (_, _) => ClearEntry()));
        grid.Controls.Add(actions, 0, 2);
        grid.SetColumnSpan(actions, 4);

        grid.Controls.Add(CreateHintBox("录入后系统会自动生成首条物流节点与记录。"), 0, 3);
        grid.SetColumnSpan(grid.GetControlFromPosition(0, 3)!, 4);
        _entryTab.Controls.Add(grid);
    }

    private void BuildNodeTab()
    {
        // 节点更新页：给已有运单追加一条物流节点，同时服务端会更新当前位置和状态。
        var grid = CreateFormGrid(4, 4);
        AddField(grid, 0, 0, "运单号", _nodeTracking);
        AddField(grid, 1, 0, "节点名称", _nodeName);
        AddField(grid, 2, 0, "操作人", _operatorName);
        AddField(grid, 3, 0, "节点描述", _nodeDetail);

        var actions = CreateActionBar();
        actions.Controls.Add(CreatePrimaryButton("提交更新", async (_, _) => await UpdateNodeAsync()));
        actions.Controls.Add(CreateSecondaryButton("清空", (_, _) => ClearNode()));
        grid.Controls.Add(actions, 0, 1);
        grid.SetColumnSpan(actions, 4);

        grid.Controls.Add(CreateHintBox("示例节点：到达分拨中心、干线运输、派送中、已签收。"), 0, 2);
        grid.SetColumnSpan(grid.GetControlFromPosition(0, 2)!, 4);
        _nodeTab.Controls.Add(grid);
    }

    private void BuildQueryTab()
    {
        // 查询页：按运单号查询主表信息和节点时间线，并显示在文本框和表格中。
        var root = CreatePageRoot();
        var search = CreateSearchRow(_queryTracking, "立即查询", async (_, _) => await QueryShipmentAsync());

        _querySummary.Dock = DockStyle.Fill;
        _querySummary.ReadOnly = true;
        _querySummary.BorderStyle = BorderStyle.None;
        _querySummary.BackColor = Color.FromArgb(250, 252, 255);
        _querySummary.Margin = new Padding(0, 12, 0, 12);
        _querySummary.Font = new Font("Microsoft YaHei UI", 10.5F);

        _nodeGrid.Dock = DockStyle.Fill;
        ConfigureGrid(_nodeGrid);

        root.Controls.Add(search, 0, 0);
        root.Controls.Add(_querySummary, 0, 1);
        root.Controls.Add(_nodeGrid, 0, 2);
        _queryTab.Controls.Add(root);
    }

    private void BuildRecordTab()
    {
        // 记录页：按运单号查询操作日志，主要用于展示建单、更新等历史动作。
        var root = CreatePageRoot();
        var search = CreateSearchRow(_recordTracking, "刷新记录", async (_, _) => await LoadRecordsAsync());

        _recordGrid.Dock = DockStyle.Fill;
        ConfigureGrid(_recordGrid);
        root.Controls.Add(search, 0, 0);
        root.Controls.Add(_recordGrid, 0, 1);
        _recordTab.Controls.Add(root);
    }

    private static TableLayoutPanel CreateSearchRow(TextBox input, string buttonText, EventHandler handler)
    {
        // 查询行是多个页面复用的小组件：左侧标签，中间输入框，右侧按钮。
        var search = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        search.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        search.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        search.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180));
        search.Controls.Add(MakeLabeled("运单号"), 0, 0);
        PrepareInput(input);
        search.Controls.Add(input, 1, 0);
        search.Controls.Add(CreatePrimaryButton(buttonText, handler), 2, 0);
        return search;
    }

    private static TableLayoutPanel CreatePageRoot()
    {
        // 查询类页面统一使用三行布局，方便保持页面风格一致。
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(24),
            Margin = new Padding(0)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 82));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 300));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        return root;
    }

    private static TableLayoutPanel CreateFormGrid(int columns, int rows)
    {
        // 表单页统一用网格布局，行高和列宽固定后可以减少控件重叠问题。
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = columns,
            RowCount = rows,
            Padding = new Padding(24),
            Margin = new Padding(0)
        };
        for (var i = 0; i < columns; i++)
        {
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / columns));
        }
        for (var i = 0; i < rows; i++)
        {
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, i < rows - 2 ? 106 : 86));
        }
        return grid;
    }

    private static FlowLayoutPanel CreateActionBar() =>
        new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 14, 0, 0),
            Margin = new Padding(0)
        };

    private static void AddField(TableLayoutPanel grid, int column, int row, string labelText, TextBox input)
    {
        // 把“字段名 + 文本框”包装成一个小布局块，避免每个字段都重复写布局代码。
        var wrapper = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0, 0, 18, 18)
        };
        wrapper.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        wrapper.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        wrapper.Controls.Add(new Label
        {
            Text = labelText,
            Dock = DockStyle.Fill,
            AutoSize = false,
            ForeColor = Color.FromArgb(45, 55, 82),
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);

        PrepareInput(input);
        wrapper.Controls.Add(input, 0, 1);
        grid.Controls.Add(wrapper, column, row);
    }

    private static Panel CreateHintBox(string text)
    {
        var box = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(248, 250, 252),
            Padding = new Padding(18),
            Margin = new Padding(0, 12, 0, 0)
        };
        box.Controls.Add(new Label
        {
            Text = text,
            Dock = DockStyle.Fill,
            AutoSize = false,
            ForeColor = Color.FromArgb(66, 78, 111),
            TextAlign = ContentAlignment.MiddleLeft
        });
        return box;
    }

    private static Label MakeHeaderLabel(string text) => new()
    {
        Text = text,
        Dock = DockStyle.Fill,
        AutoSize = false,
        ForeColor = Color.White,
        TextAlign = ContentAlignment.MiddleLeft
    };

    private static Label MakeLabeled(string text) => new()
    {
        Text = text,
        Dock = DockStyle.Fill,
        AutoSize = false,
        ForeColor = Color.FromArgb(45, 55, 82),
        TextAlign = ContentAlignment.MiddleLeft
    };

    private static void PrepareInput(TextBox input)
    {
        input.Dock = DockStyle.Fill;
        input.Margin = new Padding(0, 6, 12, 8);
        input.Font = new Font("Microsoft YaHei UI", 10F);
    }

    private static Button CreatePrimaryButton(string text, EventHandler onClick)
    {
        var button = new Button
        {
            Text = text,
            Width = 160,
            Height = 46,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(31, 111, 235),
            ForeColor = Color.White,
            Margin = new Padding(0, 6, 14, 8)
        };
        button.FlatAppearance.BorderSize = 0;
        button.Click += onClick;
        return button;
    }

    private static Button CreateSecondaryButton(string text, EventHandler onClick)
    {
        var button = new Button
        {
            Text = text,
            Width = 140,
            Height = 46,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(233, 238, 247),
            ForeColor = Color.FromArgb(25, 30, 55),
            Margin = new Padding(0, 6, 14, 8)
        };
        button.FlatAppearance.BorderSize = 0;
        button.Click += onClick;
        return button;
    }

    private void ConfigureGrid(DataGridView grid)
    {
        // 所有表格只用于展示服务端返回的数据，不允许用户在表格里直接编辑。
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.RowHeadersVisible = false;
        grid.BackgroundColor = Color.White;
        grid.BorderStyle = BorderStyle.None;
        grid.ColumnHeadersHeight = 42;
        grid.RowTemplate.Height = 34;
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(24, 41, 72);
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
        grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(31, 111, 235);
        grid.DefaultCellStyle.SelectionForeColor = Color.White;
    }

    private void ApplyRole()
    {
        // 普通用户只允许查询；管理员和物流人员可以录入快递并更新物流节点。
        _operatorName.Text = _session.UserName;
        _entryTab.Enabled = _session.Role is OperatorRole.Admin or OperatorRole.Logistics;
        _nodeTab.Enabled = _session.Role is OperatorRole.Admin or OperatorRole.Logistics;
    }

    private void UpdateClock()
    {
        _clockLabel.Text = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
    }

    private async Task ToggleConnectionAsync()
    {
        try
        {
            // 已连接时点击按钮表示断开；未连接时点击按钮表示连接服务端。
            if (_client.IsConnected)
            {
                await _client.DisposeAsync();
                _connectionLabel.Text = "未连接";
                _connectButton.Text = "连接服务器";
                _summaryLabel.Text = "系统概览\r\n\r\n当前未连接服务器。";
                return;
            }

            // 地址和端口来自顶部输入框，默认连接本机服务端 127.0.0.1:9000。
            await _client.ConnectAsync(_hostBox.Text.Trim(), int.Parse(_portBox.Text.Trim()));
            _connectionLabel.Text = "已连接";
            _connectButton.Text = "断开连接";
            await RefreshDashboardAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "连接失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task CreateShipmentAsync()
    {
        if (!ValidateConnection()) return;

        try
        {
            // 把表单内容打包成 ShipmentCreateRequest，通过 TCP 发给服务端。
            var dto = await _client.SendAsync<ShipmentSummaryDto>(
                "CreateShipment",
                new ShipmentCreateRequest(_trackingCreate.Text, _senderName.Text, _senderPhone.Text, _receiverName.Text, _receiverPhone.Text, _origin.Text, _destination.Text, _remark.Text),
                _session.Role);

            MessageBox.Show(this, $"录入成功：{dto.TrackingNumber}", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            ClearEntry();
            await RefreshDashboardAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "录入失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task UpdateNodeAsync()
    {
        if (!ValidateConnection()) return;

        try
        {
            // 节点更新只提交运单号、节点名称、节点描述和操作人，状态由服务端推断。
            var dto = await _client.SendAsync<ShipmentSummaryDto>(
                "UpdateNode",
                new ShipmentNodeUpdateRequest(_nodeTracking.Text, _nodeName.Text, _nodeDetail.Text, _operatorName.Text),
                _session.Role);

            MessageBox.Show(this, $"节点已更新，当前状态：{dto.Status}", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            ClearNode();
            await RefreshDashboardAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "更新失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task QueryShipmentAsync()
    {
        if (!ValidateConnection()) return;

        try
        {
            // 查询成功后同时刷新详情页和记录页，方便用户一次看到完整物流信息。
            var dto = await _client.SendAsync<ShipmentSummaryDto>("QueryShipment", new ShipmentQueryRequest(_queryTracking.Text), _session.Role);
            ShowShipment(dto);
            _recordTracking.Text = dto.TrackingNumber;
            await LoadRecordsAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "查询失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task LoadRecordsAsync()
    {
        if (!ValidateConnection()) return;

        try
        {
            // BindingList 可以直接绑定到 DataGridView，WinForms 会自动生成列并显示数据。
            var records = await _client.SendAsync<IReadOnlyList<TrackingRecordDto>>(
                "ListRecords",
                new ShipmentQueryRequest(_recordTracking.Text.Trim()),
                _session.Role);

            _recordGrid.DataSource = new BindingList<TrackingRecordDto>(records.ToList());
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "加载记录失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task RefreshDashboardAsync()
    {
        if (!_client.IsConnected) return;

        try
        {
            // 首页统计由服务端计算，客户端只负责展示，避免在客户端重复查询和统计数据库。
            var dto = await _client.SendAsync<SimpleStatusDto>("Dashboard", new { }, _session.Role);
            _summaryLabel.Text =
                $"系统概览\r\n\r\n" +
                $"总运单：{dto.TotalShipments}\r\n" +
                $"运输中：{dto.InTransitCount}\r\n" +
                $"已签收：{dto.DeliveredCount}\r\n" +
                $"异常件：{dto.ExceptionCount}\r\n\r\n" +
                $"服务器时间：\r\n{dto.ServerTime:yyyy-MM-dd HH:mm:ss}";
        }
        catch
        {
            _summaryLabel.Text = "系统概览\r\n\r\n无法刷新统计信息。";
        }
    }

    private void ShowShipment(ShipmentSummaryDto dto)
    {
        // 将服务端返回的 DTO 分别显示到详情文本框和物流节点表格。
        _querySummary.Text =
            $"运单号：{dto.TrackingNumber}\r\n" +
            $"状态：{dto.Status}\r\n" +
            $"发件人：{dto.SenderName} / {dto.SenderPhone}\r\n" +
            $"收件人：{dto.ReceiverName} / {dto.ReceiverPhone}\r\n" +
            $"始发地：{dto.Origin}\r\n" +
            $"目的地：{dto.Destination}\r\n" +
            $"当前位置：{dto.CurrentLocation}\r\n" +
            $"备注：{dto.Remark}\r\n" +
            $"创建时间：{dto.CreatedAt:yyyy-MM-dd HH:mm:ss}\r\n" +
            $"最后更新时间：{dto.LastUpdatedAt:yyyy-MM-dd HH:mm:ss}";

        _nodeGrid.DataSource = new BindingList<TrackingNodeDto>(dto.Nodes.ToList());
    }

    private void ClearEntry()
    {
        foreach (var box in new[] { _trackingCreate, _senderName, _senderPhone, _receiverName, _receiverPhone, _origin, _destination, _remark })
        {
            box.Clear();
        }
    }

    private void ClearNode()
    {
        foreach (var box in new[] { _nodeTracking, _nodeName, _operatorName, _nodeDetail })
        {
            box.Clear();
        }
    }

    private bool ValidateConnection()
    {
        // 所有业务请求都必须先连接服务端；未连接时直接提示用户，不发送请求。
        if (_client.IsConnected) return true;
        MessageBox.Show(this, "请先连接服务器。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return false;
    }

    private static string RoleText(OperatorRole role) => role switch
    {
        OperatorRole.Admin => "管理员",
        OperatorRole.Logistics => "物流端",
        OperatorRole.User => "用户",
        _ => role.ToString()
    };
}
