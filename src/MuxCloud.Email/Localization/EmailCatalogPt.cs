namespace MuxCloud.Email.Localization
{
    using System.Collections.Generic;

    /// <summary>
    /// Portuguese email strings.
    /// </summary>
    internal static class EmailCatalogPt
    {
        /// <summary>
        /// Strings by key.
        /// </summary>
        internal static readonly IReadOnlyDictionary<string, string> Strings = new Dictionary<string, string>
        {
            { "common.greeting", "Olá, {firstName}," },
            { "common.greeting_anonymous", "Olá," },
            { "layout.button_fallback", "Se o botão não funcionar, copie este link no seu navegador:" },
            { "layout.questions", "Dúvidas?" },
            { "layout.privacy", "Política de privacidade" },
            { "layout.terms", "Termos de serviço" },
            { "layout.preferences", "Preferências de email" },
            { "verify_email.subject", "Confirme seu email no Mux Cloud" },
            { "verify_email.preheader", "Com um clique, suas máquinas ficam a um login de distância." },
            { "verify_email.heading", "Confirme seu endereço de email" },
            { "verify_email.intro", "Obrigado por se cadastrar no Mux Cloud. Confirme este endereço e você poderá conectar suas máquinas e usar o mux pelo navegador ou pelo celular." },
            { "verify_email.button", "Confirmar email" },
            { "verify_email.expiry", "O link funciona uma vez. Contas não confirmadas em até {minutes} minutos após o cadastro são excluídas. Se você não criou uma conta, ignore este email." },
            { "welcome.subject", "Boas-vindas ao Mux Cloud" },
            { "welcome.preheader", "Conecte uma máquina e retome suas conversas de qualquer lugar." },
            { "welcome.heading", "Tudo pronto" },
            { "welcome.intro", "Seu email foi confirmado. Para acessar uma máquina de qualquer lugar, entre no Mux Cloud pelo mux nessa máquina:" },
            { "welcome.step_terminal", "Terminal: execute {command}" },
            { "welcome.step_desktop", "App para desktop ou VS Code: abra o Mux Cloud e entre" },
            { "welcome.step_dashboard", "Painel local: Configurações e depois Mux Cloud" },
            { "welcome.outro", "Quando aparecer Connected, abra o Mux Cloud e escolha a máquina. Você acessa as conversas dela exatamente como se estivesse diante dela." },
            { "welcome.button", "Abrir o Mux Cloud" },
            { "password_reset.subject", "Redefina sua senha do Mux Cloud" },
            { "password_reset.preheader", "Escolha uma nova senha. O link expira em uma hora." },
            { "password_reset.heading", "Redefina sua senha" },
            { "password_reset.intro", "Alguém pediu para redefinir a senha desta conta do Mux Cloud. Se foi você, escolha uma nova senha abaixo." },
            { "password_reset.button", "Escolher uma nova senha" },
            { "password_reset.notice", "O link funciona uma vez e expira em 1 hora. A redefinição encerra suas sessões em todos os lugares. Se você não pediu isso, ignore este email e sua senha continuará a mesma." },
            { "password_changed.subject", "Sua senha do Mux Cloud foi alterada" },
            { "password_changed.preheader", "Se não foi você, fale conosco imediatamente." },
            { "password_changed.heading", "Sua senha foi alterada" },
            { "password_changed.body", "A senha da sua conta do Mux Cloud foi alterada em {when}. As outras sessões foram encerradas." },
            { "password_changed.warning", "Se você não fez essa alteração, redefina sua senha agora e envie um email para {supportAddress}. Qualquer pessoa com a sua senha pode operar suas máquinas conectadas." },
            { "machine_enrolled.subject", "Nova máquina conectada ao Mux Cloud: {machineName}" },
            { "machine_enrolled.preheader", "Uma máquina acabou de ser conectada à sua conta." },
            { "machine_enrolled.heading", "Uma nova máquina foi conectada" },
            { "machine_enrolled.intro", "Uma máquina foi conectada à sua conta do Mux Cloud. Qualquer pessoa que tenha entrado na sua conta agora pode usar o mux nela, inclusive aprovar ferramentas." },
            { "machine_enrolled.field_machine", "Máquina" },
            { "machine_enrolled.field_host", "Host" },
            { "machine_enrolled.field_system", "Sistema" },
            { "machine_enrolled.field_ip", "IP de origem" },
            { "machine_enrolled.field_when", "Quando" },
            { "machine_enrolled.warning", "Não foi você? Revogue a máquina e altere sua senha agora." },
            { "machine_enrolled.button", "Revisar a máquina" },
            { "machine_revoked.subject", "Máquina removida do Mux Cloud: {machineName}" },
            { "machine_revoked.preheader", "Ela não poderá mais se conectar até entrar novamente." },
            { "machine_revoked.heading", "Uma máquina foi revogada" },
            { "machine_revoked.body", "{machineName} foi revogada e desconectada da sua conta do Mux Cloud. Para usá-la remotamente de novo, entre no Mux Cloud pelo mux nessa máquina." },
            { "tenant_invitation.subject", "{invitedBy} convidou você para {tenantName} no Mux Cloud" },
            { "tenant_invitation.preheader", "Participe como {role}." },
            { "tenant_invitation.heading", "Você recebeu um convite para {tenantName}" },
            { "tenant_invitation.body", "{invitedBy} convidou você para participar de {tenantName} no Mux Cloud como {role}. Entre ou crie uma conta com este endereço de email e depois aceite o convite." },
            { "tenant_invitation.button", "Ver o convite" },
            { "tenant_invitation.expiry", "O convite expira em {days} dias. Se você não esperava por ele, pode ignorar este email." },
            { "account_deleted.subject", "Sua conta do Mux Cloud foi excluída" },
            { "account_deleted.preheader", "Suas máquinas foram desconectadas e os dados da sua conta foram removidos." },
            { "account_deleted.heading", "Sua conta foi excluída" },
            { "account_deleted.body", "Sua conta do Mux Cloud e a lista de máquinas dela foram excluídas, e todas as máquinas foram desconectadas. O Mux Cloud nunca armazenou conversas; elas continuam nas suas máquinas." },
            { "account_deleted.support", "Se você não pediu isso, envie um email para {supportAddress}." },
            { "admin_test.subject", "Email de teste do Mux Cloud" },
            { "admin_test.preheader", "O envio de email funciona." },
            { "admin_test.heading", "O envio de email funciona" },
            { "admin_test.body", "Esta é uma mensagem de teste do Mux Cloud. Se você consegue lê-la, o email de saída está configurado corretamente." },
            { "admin_test.field_node", "Nó" },
            { "admin_test.field_provider", "Provedor" },
            { "admin_test.field_sent", "Enviado" }
        };
    }
}
