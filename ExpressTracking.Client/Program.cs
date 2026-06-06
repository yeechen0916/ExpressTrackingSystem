namespace ExpressTracking.Client;

// WinForms 客户端入口。程序先显示登录窗体，登录成功后再进入主业务界面。
internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // 初始化 WinForms 的默认配置，例如高 DPI、字体渲染和控件样式。
        ApplicationConfiguration.Initialize();

        // 使用 ShowDialog 让登录窗口以模态方式显示，用户必须先完成登录才能继续。
        using var login = new LoginForm();
        if (login.ShowDialog() != DialogResult.OK || login.Session is null)
        {
            return;
        }

        // 登录成功后，把 SessionInfo 传给主窗体，主窗体根据角色控制功能权限。
        Application.Run(new MainForm(login.Session));
    }
}
