namespace MuxCloud.Email.Localization
{
    using System.Collections.Generic;

    /// <summary>
    /// Simplified Chinese email strings.
    /// </summary>
    internal static class EmailCatalogZh
    {
        /// <summary>
        /// Strings by key.
        /// </summary>
        internal static readonly IReadOnlyDictionary<string, string> Strings = new Dictionary<string, string>
        {
            { "common.greeting", "{firstName}，你好：" },
            { "common.greeting_anonymous", "你好：" },
            { "layout.button_fallback", "如果按钮无法使用，请将此链接复制到浏览器中：" },
            { "layout.questions", "有疑问？" },
            { "layout.privacy", "隐私政策" },
            { "layout.terms", "服务条款" },
            { "layout.preferences", "邮件偏好设置" },
            { "verify_email.subject", "确认你在 Mux Cloud 的邮箱地址" },
            { "verify_email.preheader", "只需点击一下，登录即可使用你的机器。" },
            { "verify_email.heading", "确认你的邮箱地址" },
            { "verify_email.intro", "感谢注册 Mux Cloud。确认此地址后，你就可以连接你的机器，并在浏览器或手机上使用 mux。" },
            { "verify_email.button", "确认邮箱" },
            { "verify_email.expiry", "此链接仅可使用一次。注册后 {minutes} 分钟内未确认的账户将被删除。如果你没有创建账户，请忽略此邮件。" },
            { "welcome.subject", "欢迎使用 Mux Cloud" },
            { "welcome.preheader", "连接一台机器，随时随地继续你的对话。" },
            { "welcome.heading", "一切就绪" },
            { "welcome.intro", "你的邮箱已确认。要从任何地方访问一台机器，请在该机器上通过 mux 登录 Mux Cloud：" },
            { "welcome.step_terminal", "终端：运行 {command}" },
            { "welcome.step_desktop", "桌面应用或 VS Code：打开 Mux Cloud 并登录" },
            { "welcome.step_dashboard", "本地控制台：设置，然后选择 Mux Cloud" },
            { "welcome.outro", "显示“Connected”后，打开 Mux Cloud 并选择该机器。你看到的对话与坐在这台机器前时完全一样。" },
            { "welcome.button", "打开 Mux Cloud" },
            { "password_reset.subject", "重置你的 Mux Cloud 密码" },
            { "password_reset.preheader", "请设置新密码。链接将在一小时后失效。" },
            { "password_reset.heading", "重置密码" },
            { "password_reset.intro", "有人请求重置此 Mux Cloud 账户的密码。如果是你本人，请在下方设置新密码。" },
            { "password_reset.button", "设置新密码" },
            { "password_reset.notice", "此链接仅可使用一次，1 小时后失效。重置密码会让你在所有地方退出登录。如果你没有发出此请求，请忽略此邮件，你的密码不会改变。" },
            { "password_changed.subject", "你的 Mux Cloud 密码已更改" },
            { "password_changed.preheader", "如果这不是你本人的操作，请立即联系我们。" },
            { "password_changed.heading", "你的密码已更改" },
            { "password_changed.body", "你的 Mux Cloud 账户密码已于 {when} 更改。其他会话均已退出登录。" },
            { "password_changed.warning", "如果这不是你本人的操作，请立即重置密码并发送邮件至 {supportAddress}。任何知道你密码的人都可以操作你已连接的机器。" },
            { "machine_enrolled.subject", "新机器已连接到 Mux Cloud：{machineName}" },
            { "machine_enrolled.preheader", "刚刚有一台机器连接到了你的账户。" },
            { "machine_enrolled.heading", "有新机器已连接" },
            { "machine_enrolled.intro", "有一台机器已连接到你的 Mux Cloud 账户。现在，任何登录你账户的人都可以在这台机器上使用 mux，包括批准工具。" },
            { "machine_enrolled.field_machine", "机器" },
            { "machine_enrolled.field_host", "主机" },
            { "machine_enrolled.field_system", "系统" },
            { "machine_enrolled.field_ip", "来源 IP" },
            { "machine_enrolled.field_when", "时间" },
            { "machine_enrolled.warning", "不是你本人？请立即吊销这台机器并更改密码。" },
            { "machine_enrolled.button", "查看机器" },
            { "machine_revoked.subject", "机器已从 Mux Cloud 移除：{machineName}" },
            { "machine_revoked.preheader", "在重新登录之前，它将无法再连接。" },
            { "machine_revoked.heading", "一台机器已被吊销" },
            { "machine_revoked.body", "{machineName} 已被吊销，并已与你的 Mux Cloud 账户断开连接。若要再次远程使用，请在该机器上通过 mux 登录 Mux Cloud。" },
            { "tenant_invitation.subject", "{invitedBy} 邀请你加入 Mux Cloud 上的 {tenantName}" },
            { "tenant_invitation.preheader", "以 {role} 身份加入。" },
            { "tenant_invitation.heading", "你受邀加入 {tenantName}" },
            { "tenant_invitation.body", "{invitedBy} 邀请你以 {role} 身份加入 Mux Cloud 上的 {tenantName}。请使用此邮箱地址登录或创建账户，然后接受邀请。" },
            { "tenant_invitation.button", "查看邀请" },
            { "tenant_invitation.expiry", "此邀请将在 {days} 天后过期。如果你没有预期收到此邀请，可以忽略此邮件。" },
            { "account_deleted.subject", "你的 Mux Cloud 账户已删除" },
            { "account_deleted.preheader", "你的机器已断开连接，账户数据已移除。" },
            { "account_deleted.heading", "你的账户已删除" },
            { "account_deleted.body", "你的 Mux Cloud 账户及其机器列表已删除，所有机器均已断开连接。Mux Cloud 从未存储过对话，它们仍保留在你的机器上。" },
            { "account_deleted.support", "如果你没有发出此请求，请发送邮件至 {supportAddress}。" },
            { "admin_test.subject", "Mux Cloud 测试邮件" },
            { "admin_test.preheader", "邮件发送正常。" },
            { "admin_test.heading", "邮件发送正常" },
            { "admin_test.body", "这是一封来自 Mux Cloud 的测试邮件。如果你能读到它，说明外发邮件已正确配置。" },
            { "admin_test.field_node", "节点" },
            { "admin_test.field_provider", "服务提供商" },
            { "admin_test.field_sent", "发送时间" }
        };
    }
}
