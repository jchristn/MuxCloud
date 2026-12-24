namespace MuxCloud.Email.Localization
{
    using System.Collections.Generic;

    /// <summary>
    /// Russian email strings.
    /// </summary>
    internal static class EmailCatalogRu
    {
        /// <summary>
        /// Strings by key.
        /// </summary>
        internal static readonly IReadOnlyDictionary<string, string> Strings = new Dictionary<string, string>
        {
            { "common.greeting", "Здравствуйте, {firstName}!" },
            { "common.greeting_anonymous", "Здравствуйте!" },
            { "layout.button_fallback", "Если кнопка не работает, скопируйте эту ссылку в браузер:" },
            { "layout.questions", "Есть вопросы?" },
            { "layout.privacy", "Политика конфиденциальности" },
            { "layout.terms", "Условия использования" },
            { "layout.preferences", "Настройки рассылки" },
            { "verify_email.subject", "Подтвердите адрес эл. почты для Mux Cloud" },
            { "verify_email.preheader", "Один клик, и ваши машины будут доступны после входа." },
            { "verify_email.heading", "Подтвердите адрес эл. почты" },
            { "verify_email.intro", "Спасибо за регистрацию в Mux Cloud. Подтвердите этот адрес, и вы сможете подключить свои машины и пользоваться mux из браузера или с телефона." },
            { "verify_email.button", "Подтвердить адрес" },
            { "verify_email.expiry", "Ссылка действует один раз. Аккаунты, не подтверждённые в течение {minutes} мин. после регистрации, удаляются. Если вы не создавали аккаунт, просто проигнорируйте это письмо." },
            { "welcome.subject", "Добро пожаловать в Mux Cloud" },
            { "welcome.preheader", "Подключите машину и продолжайте диалоги где угодно." },
            { "welcome.heading", "Всё готово" },
            { "welcome.intro", "Ваш адрес подтверждён. Чтобы работать с машиной откуда угодно, войдите в Mux Cloud из mux на этой машине:" },
            { "welcome.step_terminal", "Терминал: выполните {command}" },
            { "welcome.step_desktop", "Приложение для компьютера или VS Code: откройте Mux Cloud и войдите" },
            { "welcome.step_dashboard", "Локальная панель: Настройки, затем Mux Cloud" },
            { "welcome.outro", "Когда появится статус Connected, откройте Mux Cloud и выберите машину. Вы получите её диалоги точно так же, как если бы сидели за ней." },
            { "welcome.button", "Открыть Mux Cloud" },
            { "password_reset.subject", "Сброс пароля Mux Cloud" },
            { "password_reset.preheader", "Задайте новый пароль. Ссылка действует один час." },
            { "password_reset.heading", "Сбросьте пароль" },
            { "password_reset.intro", "Кто-то запросил сброс пароля для этого аккаунта Mux Cloud. Если это были вы, задайте новый пароль ниже." },
            { "password_reset.button", "Задать новый пароль" },
            { "password_reset.notice", "Ссылка действует один раз и истекает через 1 час. После сброса вы выйдете из всех сеансов. Если вы этого не запрашивали, проигнорируйте письмо, и ваш пароль останется прежним." },
            { "password_changed.subject", "Пароль Mux Cloud изменён" },
            { "password_changed.preheader", "Если это были не вы, немедленно свяжитесь с нами." },
            { "password_changed.heading", "Ваш пароль изменён" },
            { "password_changed.body", "Пароль вашего аккаунта Mux Cloud был изменён {when}. Остальные сеансы завершены." },
            { "password_changed.warning", "Если вы не меняли пароль, сбросьте его сейчас и напишите на {supportAddress}. Любой, кто знает ваш пароль, может управлять вашими подключёнными машинами." },
            { "machine_enrolled.subject", "Новая машина подключена к Mux Cloud: {machineName}" },
            { "machine_enrolled.preheader", "К вашему аккаунту только что подключили машину." },
            { "machine_enrolled.heading", "Подключена новая машина" },
            { "machine_enrolled.intro", "К вашему аккаунту Mux Cloud подключена машина. Любой, кто вошёл в ваш аккаунт, теперь может пользоваться на ней mux, включая одобрение инструментов." },
            { "machine_enrolled.field_machine", "Машина" },
            { "machine_enrolled.field_host", "Хост" },
            { "machine_enrolled.field_system", "Система" },
            { "machine_enrolled.field_ip", "С IP-адреса" },
            { "machine_enrolled.field_when", "Когда" },
            { "machine_enrolled.warning", "Это были не вы? Отзовите машину и смените пароль прямо сейчас." },
            { "machine_enrolled.button", "Проверить машину" },
            { "machine_revoked.subject", "Машина удалена из Mux Cloud: {machineName}" },
            { "machine_revoked.preheader", "Она не сможет подключиться, пока на ней снова не выполнят вход." },
            { "machine_revoked.heading", "Машина отозвана" },
            { "machine_revoked.body", "Машина {machineName} отозвана и отключена от вашего аккаунта Mux Cloud. Чтобы снова работать с ней удалённо, войдите в Mux Cloud из mux на этой машине." },
            { "tenant_invitation.subject", "{invitedBy} приглашает вас в {tenantName} в Mux Cloud" },
            { "tenant_invitation.preheader", "Роль: {role}." },
            { "tenant_invitation.heading", "Вас пригласили в {tenantName}" },
            { "tenant_invitation.body", "{invitedBy} приглашает вас присоединиться к {tenantName} в Mux Cloud с ролью {role}. Войдите или создайте аккаунт с этим адресом эл. почты, затем примите приглашение." },
            { "tenant_invitation.button", "Посмотреть приглашение" },
            { "tenant_invitation.expiry", "Срок действия приглашения: {days} дн. Если вы его не ждали, просто проигнорируйте это письмо." },
            { "account_deleted.subject", "Ваш аккаунт Mux Cloud удалён" },
            { "account_deleted.preheader", "Ваши машины отключены, а данные аккаунта удалены." },
            { "account_deleted.heading", "Ваш аккаунт удалён" },
            { "account_deleted.body", "Ваш аккаунт Mux Cloud и список его машин удалены, а все машины отключены. Mux Cloud никогда не хранил диалоги; они остаются на ваших машинах." },
            { "account_deleted.support", "Если вы этого не запрашивали, напишите на {supportAddress}." },
            { "admin_test.subject", "Тестовое письмо Mux Cloud" },
            { "admin_test.preheader", "Отправка писем работает." },
            { "admin_test.heading", "Отправка писем работает" },
            { "admin_test.body", "Это тестовое сообщение от Mux Cloud. Если вы его читаете, исходящая почта настроена правильно." },
            { "admin_test.field_node", "Узел" },
            { "admin_test.field_provider", "Провайдер" },
            { "admin_test.field_sent", "Отправлено" }
        };
    }
}
