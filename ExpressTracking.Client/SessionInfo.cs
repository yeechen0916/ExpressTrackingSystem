using ExpressTracking.Shared;

namespace ExpressTracking.Client;

// 登录成功后保存到内存中的会话信息。
// MainForm 通过它知道当前用户名和角色，从而控制页面权限和请求中的 Role 字段。
public sealed record SessionInfo(string UserName, OperatorRole Role);
