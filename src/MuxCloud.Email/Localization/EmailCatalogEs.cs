namespace MuxCloud.Email.Localization
{
    using System.Collections.Generic;

    /// <summary>
    /// Spanish email strings.
    /// </summary>
    internal static class EmailCatalogEs
    {
        /// <summary>
        /// Strings by key.
        /// </summary>
        internal static readonly IReadOnlyDictionary<string, string> Strings = new Dictionary<string, string>
        {
            { "common.greeting", "Hola, {firstName}:" },
            { "common.greeting_anonymous", "Hola:" },
            { "layout.button_fallback", "Si el botón no funciona, copia este enlace en tu navegador:" },
            { "layout.questions", "¿Tienes preguntas?" },
            { "layout.privacy", "Política de privacidad" },
            { "layout.terms", "Términos del servicio" },
            { "layout.preferences", "Preferencias de correo" },
            { "verify_email.subject", "Confirma tu correo para Mux Cloud" },
            { "verify_email.preheader", "Un clic y tus equipos quedarán a un inicio de sesión de distancia." },
            { "verify_email.heading", "Confirma tu dirección de correo" },
            { "verify_email.intro", "Gracias por registrarte en Mux Cloud. Confirma esta dirección y podrás conectar tus equipos y usar mux desde tu navegador o tu teléfono." },
            { "verify_email.button", "Confirmar correo" },
            { "verify_email.expiry", "El enlace funciona una sola vez. Las cuentas que no se confirman en los {minutes} minutos siguientes al registro se eliminan. Si no creaste una cuenta, ignora este correo." },
            { "welcome.subject", "Te damos la bienvenida a Mux Cloud" },
            { "welcome.preheader", "Conecta un equipo y retoma tus conversaciones desde cualquier lugar." },
            { "welcome.heading", "Todo listo" },
            { "welcome.intro", "Tu correo está confirmado. Para acceder a un equipo desde cualquier lugar, inicia sesión en Mux Cloud desde mux en ese equipo:" },
            { "welcome.step_terminal", "Terminal: ejecuta {command}" },
            { "welcome.step_desktop", "Aplicación de escritorio o VS Code: abre Mux Cloud e inicia sesión" },
            { "welcome.step_dashboard", "Panel local: Configuración y luego Mux Cloud" },
            { "welcome.outro", "Cuando aparezca Connected, abre Mux Cloud y elige el equipo. Verás sus conversaciones exactamente como si estuvieras frente a él." },
            { "welcome.button", "Abrir Mux Cloud" },
            { "password_reset.subject", "Restablece tu contraseña de Mux Cloud" },
            { "password_reset.preheader", "Elige una contraseña nueva. El enlace caduca en una hora." },
            { "password_reset.heading", "Restablece tu contraseña" },
            { "password_reset.intro", "Alguien pidió restablecer la contraseña de esta cuenta de Mux Cloud. Si fuiste tú, elige una contraseña nueva a continuación." },
            { "password_reset.button", "Elegir una contraseña nueva" },
            { "password_reset.notice", "El enlace funciona una sola vez y caduca en 1 hora. Al restablecerla se cerrará tu sesión en todas partes. Si no lo pediste, ignora este correo y tu contraseña seguirá igual." },
            { "password_changed.subject", "Tu contraseña de Mux Cloud cambió" },
            { "password_changed.preheader", "Si no fuiste tú, contáctanos de inmediato." },
            { "password_changed.heading", "Tu contraseña cambió" },
            { "password_changed.body", "La contraseña de tu cuenta de Mux Cloud se cambió el {when}. Se cerraron las demás sesiones." },
            { "password_changed.warning", "Si no hiciste este cambio, restablece tu contraseña ahora y escribe a {supportAddress}. Cualquier persona que tenga tu contraseña puede operar tus equipos conectados." },
            { "machine_enrolled.subject", "Nuevo equipo conectado a Mux Cloud: {machineName}" },
            { "machine_enrolled.preheader", "Se acaba de conectar un equipo a tu cuenta." },
            { "machine_enrolled.heading", "Se conectó un equipo nuevo" },
            { "machine_enrolled.intro", "Se conectó un equipo a tu cuenta de Mux Cloud. Cualquier persona con sesión iniciada en tu cuenta ahora puede usar mux en él, incluida la aprobación de herramientas." },
            { "machine_enrolled.field_machine", "Equipo" },
            { "machine_enrolled.field_host", "Host" },
            { "machine_enrolled.field_system", "Sistema" },
            { "machine_enrolled.field_ip", "Desde la IP" },
            { "machine_enrolled.field_when", "Cuándo" },
            { "machine_enrolled.warning", "¿No fuiste tú? Revoca el equipo y cambia tu contraseña ahora." },
            { "machine_enrolled.button", "Revisar el equipo" },
            { "machine_revoked.subject", "Equipo eliminado de Mux Cloud: {machineName}" },
            { "machine_revoked.preheader", "Ya no podrá conectarse hasta que vuelva a iniciar sesión." },
            { "machine_revoked.heading", "Se revocó un equipo" },
            { "machine_revoked.body", "{machineName} se revocó y se desconectó de tu cuenta de Mux Cloud. Para volver a usarlo de forma remota, inicia sesión en Mux Cloud desde mux en ese equipo." },
            { "tenant_invitation.subject", "{invitedBy} te invitó a {tenantName} en Mux Cloud" },
            { "tenant_invitation.preheader", "Únete como {role}." },
            { "tenant_invitation.heading", "Tienes una invitación a {tenantName}" },
            { "tenant_invitation.body", "{invitedBy} te invitó a unirte a {tenantName} en Mux Cloud como {role}. Inicia sesión o crea una cuenta con esta dirección de correo y luego acepta la invitación." },
            { "tenant_invitation.button", "Ver la invitación" },
            { "tenant_invitation.expiry", "La invitación caduca en {days} días. Si no la esperabas, puedes ignorar este correo." },
            { "account_deleted.subject", "Se eliminó tu cuenta de Mux Cloud" },
            { "account_deleted.preheader", "Tus equipos se desconectaron y se eliminaron los datos de tu cuenta." },
            { "account_deleted.heading", "Se eliminó tu cuenta" },
            { "account_deleted.body", "Se eliminaron tu cuenta de Mux Cloud y su lista de equipos, y se desconectaron todos los equipos. Mux Cloud nunca almacenó tus conversaciones; siguen en tus equipos." },
            { "account_deleted.support", "Si no lo pediste, escribe a {supportAddress}." },
            { "admin_test.subject", "Correo de prueba de Mux Cloud" },
            { "admin_test.preheader", "El envío de correo funciona." },
            { "admin_test.heading", "El envío de correo funciona" },
            { "admin_test.body", "Este es un mensaje de prueba de Mux Cloud. Si puedes leerlo, el correo saliente está bien configurado." },
            { "admin_test.field_node", "Nodo" },
            { "admin_test.field_provider", "Proveedor" },
            { "admin_test.field_sent", "Enviado" }
        };
    }
}
