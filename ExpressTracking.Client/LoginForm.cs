using System.Drawing;
using ExpressTracking.Shared;

namespace ExpressTracking.Client;

// 登录窗口负责收集用户名、密码和角色。
// 这里使用固定示例账号，方便课程演示；真实项目一般会改成调用服务端登录接口。
public sealed class LoginForm : Form
{
    private readonly TextBox _userBox = new();
    private readonly TextBox _passBox = new();
    private readonly ComboBox _roleBox = new();
    private readonly Label _messageLabel = new();

    public SessionInfo? Session { get; private set; }

    public LoginForm()
    {
        Text = "快递物流跟踪系统 - 登录";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(760, 700);
        MinimumSize = new Size(760, 700);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        BackColor = Color.FromArgb(242, 245, 250);
        Font = new Font("Microsoft YaHei UI", 10F);
        AutoScaleMode = AutoScaleMode.Dpi;

        BuildUi();
    }

    private void BuildUi()
    {
        // 使用 TableLayoutPanel 做登录页布局，可以避免控件在不同 DPI 下重叠。
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 3,
            Padding = new Padding(48),
            Margin = new Padding(0)
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 420));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 84));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 430));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var title = new Label
        {
            Text = "快递物流跟踪系统",
            Dock = DockStyle.Fill,
            Font = new Font("Microsoft YaHei UI", 22F, FontStyle.Bold),
            ForeColor = Color.FromArgb(24, 41, 72),
            TextAlign = ContentAlignment.MiddleCenter,
            AutoSize = false
        };
        root.Controls.Add(title, 0, 0);
        root.SetColumnSpan(title, 3);

        var card = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            ColumnCount = 1,
            RowCount = 8,
            Padding = new Padding(28),
            Margin = new Padding(0)
        };
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));

        AddField(card, "用户名", _userBox, 0);
        AddField(card, "密码", _passBox, 2);
        _passBox.UseSystemPasswordChar = true;
        AddField(card, "登录角色", _roleBox, 4);

        // 角色来自共享项目中的 OperatorRole 枚举，保证客户端和服务端角色名称一致。
        _roleBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _roleBox.Items.AddRange(Enum.GetNames<OperatorRole>());
        _roleBox.SelectedIndex = 0;

        _messageLabel.Dock = DockStyle.Fill;
        _messageLabel.ForeColor = Color.FromArgb(92, 102, 128);
        _messageLabel.Text = "示例：admin / admin123";
        _messageLabel.TextAlign = ContentAlignment.MiddleLeft;
        card.Controls.Add(_messageLabel, 0, 6);

        var loginButton = new Button
        {
            Text = "登录系统",
            Dock = DockStyle.Fill,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(31, 111, 235),
            ForeColor = Color.White
        };
        loginButton.FlatAppearance.BorderSize = 0;
        loginButton.Click += (_, _) => TryLogin();
        card.Controls.Add(loginButton, 0, 7);

        root.Controls.Add(card, 1, 1);
        Controls.Add(root);
    }

    private static void AddField(TableLayoutPanel panel, string labelText, Control input, int row)
    {
        // 每个输入项由“标签 + 输入控件”两行组成，调用方只需要传入行号和控件。
        panel.Controls.Add(new Label
        {
            Text = labelText,
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(45, 55, 82),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoSize = false
        }, 0, row);

        input.Dock = DockStyle.Fill;
        input.Margin = new Padding(0, 0, 0, 12);
        panel.Controls.Add(input, 0, row + 1);
    }

    private void TryLogin()
    {
        // 读取用户输入并去掉用户名两端空格，密码不 Trim，避免改变用户真实输入。
        var user = _userBox.Text.Trim();
        var pass = _passBox.Text;
        var role = Enum.Parse<OperatorRole>(_roleBox.SelectedItem?.ToString() ?? nameof(OperatorRole.User));

        // 固定账号用于实验演示：不同角色进入系统后，可操作的页面不同。
        var ok = role switch
        {
            OperatorRole.Admin => user == "admin" && pass == "admin123",
            OperatorRole.Logistics => user == "logistics" && pass == "logistics123",
            OperatorRole.User => user == "user" && pass == "user123",
            _ => false
        };

        if (!ok)
        {
            _messageLabel.Text = "账号、密码或角色不匹配。";
            _messageLabel.ForeColor = Color.FromArgb(184, 48, 48);
            return;
        }

        // 登录成功后保存会话信息，Program.cs 会把 Session 传给 MainForm。
        Session = new SessionInfo(user, role);
        DialogResult = DialogResult.OK;
        Close();
    }
}
