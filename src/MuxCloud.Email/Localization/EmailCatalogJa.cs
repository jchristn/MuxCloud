namespace MuxCloud.Email.Localization
{
    using System.Collections.Generic;

    /// <summary>
    /// Japanese email strings.
    /// </summary>
    internal static class EmailCatalogJa
    {
        /// <summary>
        /// Strings by key.
        /// </summary>
        internal static readonly IReadOnlyDictionary<string, string> Strings = new Dictionary<string, string>
        {
            { "common.greeting", "{firstName} さん、こんにちは。" },
            { "common.greeting_anonymous", "こんにちは。" },
            { "layout.button_fallback", "ボタンが機能しない場合は、このリンクをブラウザにコピーしてください：" },
            { "layout.questions", "ご質問はありますか？" },
            { "layout.privacy", "プライバシーポリシー" },
            { "layout.terms", "利用規約" },
            { "layout.preferences", "メールの設定" },
            { "verify_email.subject", "Mux Cloud のメールアドレスを確認してください" },
            { "verify_email.preheader", "ワンクリックで、サインインするだけでマシンを使えるようになります。" },
            { "verify_email.heading", "メールアドレスを確認してください" },
            { "verify_email.intro", "Mux Cloud にご登録いただきありがとうございます。このアドレスを確認すると、マシンを接続して、ブラウザやスマートフォンから mux を使えるようになります。" },
            { "verify_email.button", "メールアドレスを確認" },
            { "verify_email.expiry", "このリンクは 1 回だけ使用できます。登録から {minutes} 分以内に確認されなかったアカウントは削除されます。アカウントを作成した覚えがない場合は、このメールを無視してください。" },
            { "welcome.subject", "Mux Cloud へようこそ" },
            { "welcome.preheader", "マシンを接続して、どこからでも会話を続けましょう。" },
            { "welcome.heading", "準備が整いました" },
            { "welcome.intro", "メールアドレスが確認されました。どこからでもマシンにアクセスするには、そのマシンの mux から Mux Cloud にサインインしてください：" },
            { "welcome.step_terminal", "ターミナル：{command} を実行" },
            { "welcome.step_desktop", "デスクトップアプリまたは VS Code：Mux Cloud を開いてサインイン" },
            { "welcome.step_dashboard", "ローカルダッシュボード：設定から Mux Cloud を選択" },
            { "welcome.outro", "「Connected」と表示されたら、Mux Cloud を開いてマシンを選んでください。そのマシンの前に座っているときとまったく同じように会話を利用できます。" },
            { "welcome.button", "Mux Cloud を開く" },
            { "password_reset.subject", "Mux Cloud のパスワードのリセット" },
            { "password_reset.preheader", "新しいパスワードを設定してください。リンクは 1 時間で有効期限が切れます。" },
            { "password_reset.heading", "パスワードのリセット" },
            { "password_reset.intro", "この Mux Cloud アカウントのパスワードのリセットがリクエストされました。ご本人の場合は、以下から新しいパスワードを設定してください。" },
            { "password_reset.button", "新しいパスワードを設定" },
            { "password_reset.notice", "このリンクは 1 回だけ使用でき、1 時間で有効期限が切れます。リセットすると、すべての場所でサインアウトされます。リクエストした覚えがない場合は、このメールを無視してください。パスワードは変更されません。" },
            { "password_changed.subject", "Mux Cloud のパスワードが変更されました" },
            { "password_changed.preheader", "心当たりがない場合は、すぐにご連絡ください。" },
            { "password_changed.heading", "パスワードが変更されました" },
            { "password_changed.body", "Mux Cloud アカウントのパスワードが {when} に変更されました。他のセッションはサインアウトされました。" },
            { "password_changed.warning", "この変更に心当たりがない場合は、今すぐパスワードをリセットし、{supportAddress} までメールでご連絡ください。パスワードを知っている人は誰でも、接続済みのマシンを操作できます。" },
            { "machine_enrolled.subject", "新しいマシンが Mux Cloud に接続されました：{machineName}" },
            { "machine_enrolled.preheader", "アカウントにマシンが接続されました。" },
            { "machine_enrolled.heading", "新しいマシンが接続されました" },
            { "machine_enrolled.intro", "Mux Cloud アカウントにマシンが接続されました。アカウントにサインインしている人は誰でも、このマシンで mux を使用できます。ツールの承認も含まれます。" },
            { "machine_enrolled.field_machine", "マシン" },
            { "machine_enrolled.field_host", "ホスト" },
            { "machine_enrolled.field_system", "システム" },
            { "machine_enrolled.field_ip", "接続元 IP" },
            { "machine_enrolled.field_when", "日時" },
            { "machine_enrolled.warning", "心当たりがない場合は、今すぐマシンを失効させ、パスワードを変更してください。" },
            { "machine_enrolled.button", "マシンを確認" },
            { "machine_revoked.subject", "マシンが Mux Cloud から削除されました：{machineName}" },
            { "machine_revoked.preheader", "再びサインインするまで、このマシンは接続できません。" },
            { "machine_revoked.heading", "マシンが失効しました" },
            { "machine_revoked.body", "{machineName} は失効し、Mux Cloud アカウントから切断されました。再びリモートで使用するには、そのマシンの mux から Mux Cloud にサインインしてください。" },
            { "tenant_invitation.subject", "{invitedBy} さんから Mux Cloud の {tenantName} への招待が届きました" },
            { "tenant_invitation.preheader", "{role} として参加できます。" },
            { "tenant_invitation.heading", "{tenantName} に招待されました" },
            { "tenant_invitation.body", "{invitedBy} さんから、Mux Cloud の {tenantName} に {role} として参加するよう招待されました。このメールアドレスでサインインするかアカウントを作成してから、招待を承諾してください。" },
            { "tenant_invitation.button", "招待を確認" },
            { "tenant_invitation.expiry", "この招待は {days} 日で有効期限が切れます。心当たりがない場合は、このメールを無視してかまいません。" },
            { "account_deleted.subject", "Mux Cloud アカウントが削除されました" },
            { "account_deleted.preheader", "マシンは切断され、アカウントデータは削除されました。" },
            { "account_deleted.heading", "アカウントが削除されました" },
            { "account_deleted.body", "Mux Cloud アカウントとそのマシン一覧が削除され、すべてのマシンが切断されました。Mux Cloud が会話を保存したことは一度もありません。会話はお使いのマシンに残っています。" },
            { "account_deleted.support", "このリクエストに心当たりがない場合は、{supportAddress} までメールでご連絡ください。" },
            { "admin_test.subject", "Mux Cloud テストメール" },
            { "admin_test.preheader", "メール配信は正常に動作しています。" },
            { "admin_test.heading", "メール配信は正常に動作しています" },
            { "admin_test.body", "これは Mux Cloud からのテストメッセージです。このメッセージが読めれば、送信メールは正しく設定されています。" },
            { "admin_test.field_node", "ノード" },
            { "admin_test.field_provider", "プロバイダー" },
            { "admin_test.field_sent", "送信日時" }
        };
    }
}
