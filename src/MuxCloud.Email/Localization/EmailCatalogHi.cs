namespace MuxCloud.Email.Localization
{
    using System.Collections.Generic;

    /// <summary>
    /// Hindi email strings.
    /// </summary>
    internal static class EmailCatalogHi
    {
        /// <summary>
        /// Strings by key.
        /// </summary>
        internal static readonly IReadOnlyDictionary<string, string> Strings = new Dictionary<string, string>
        {
            { "common.greeting", "नमस्ते {firstName}," },
            { "common.greeting_anonymous", "नमस्ते," },
            { "layout.button_fallback", "अगर बटन काम न करे, तो यह लिंक अपने ब्राउज़र में कॉपी करें:" },
            { "layout.questions", "कोई सवाल?" },
            { "layout.privacy", "गोपनीयता नीति" },
            { "layout.terms", "सेवा की शर्तें" },
            { "layout.preferences", "ईमेल प्राथमिकताएँ" },
            { "verify_email.subject", "Mux Cloud के लिए अपना ईमेल कन्फ़र्म करें" },
            { "verify_email.preheader", "बस एक क्लिक, और आपकी मशीनें सिर्फ़ एक साइन इन की दूरी पर होंगी।" },
            { "verify_email.heading", "अपना ईमेल पता कन्फ़र्म करें" },
            { "verify_email.intro", "Mux Cloud के लिए साइन अप करने के लिए धन्यवाद। यह पता कन्फ़र्म करें, फिर आप अपनी मशीनें कनेक्ट कर सकते हैं और अपने ब्राउज़र या फ़ोन से mux इस्तेमाल कर सकते हैं।" },
            { "verify_email.button", "ईमेल कन्फ़र्म करें" },
            { "verify_email.expiry", "यह लिंक सिर्फ़ एक बार काम करता है। साइन अप करने के {minutes} मिनट के अंदर कन्फ़र्म न किए गए खाते हटा दिए जाते हैं। अगर आपने खाता नहीं बनाया है, तो इस ईमेल को अनदेखा करें।" },
            { "welcome.subject", "Mux Cloud में आपका स्वागत है" },
            { "welcome.preheader", "एक मशीन कनेक्ट करें और अपनी बातचीत कहीं से भी जारी रखें।" },
            { "welcome.heading", "सब तैयार है" },
            { "welcome.intro", "आपका ईमेल कन्फ़र्म हो गया है। किसी मशीन तक कहीं से भी पहुँचने के लिए, उस मशीन पर mux से Mux Cloud में साइन इन करें:" },
            { "welcome.step_terminal", "टर्मिनल: {command} चलाएँ" },
            { "welcome.step_desktop", "डेस्कटॉप ऐप या VS Code: Mux Cloud खोलें और साइन इन करें" },
            { "welcome.step_dashboard", "लोकल डैशबोर्ड: सेटिंग्स, फिर Mux Cloud" },
            { "welcome.outro", "जब यह “Connected” दिखाए, तो Mux Cloud खोलें और मशीन चुनें। आपको उसकी बातचीत ठीक वैसे ही मिलेगी जैसे आप उसी मशीन के सामने बैठे हों।" },
            { "welcome.button", "Mux Cloud खोलें" },
            { "password_reset.subject", "अपना Mux Cloud पासवर्ड रीसेट करें" },
            { "password_reset.preheader", "नया पासवर्ड चुनें। लिंक एक घंटे में समाप्त हो जाता है।" },
            { "password_reset.heading", "अपना पासवर्ड रीसेट करें" },
            { "password_reset.intro", "किसी ने इस Mux Cloud खाते का पासवर्ड रीसेट करने का अनुरोध किया है। अगर यह आप थे, तो नीचे नया पासवर्ड चुनें।" },
            { "password_reset.button", "नया पासवर्ड चुनें" },
            { "password_reset.notice", "यह लिंक सिर्फ़ एक बार काम करता है और 1 घंटे में समाप्त हो जाता है। रीसेट करने से आप हर जगह से साइन आउट हो जाएँगे। अगर आपने यह अनुरोध नहीं किया है, तो इस ईमेल को अनदेखा करें, आपका पासवर्ड वही रहेगा।" },
            { "password_changed.subject", "आपका Mux Cloud पासवर्ड बदल गया है" },
            { "password_changed.preheader", "अगर यह आप नहीं थे, तो तुरंत हमसे संपर्क करें।" },
            { "password_changed.heading", "आपका पासवर्ड बदल गया है" },
            { "password_changed.body", "आपके Mux Cloud खाते का पासवर्ड {when} को बदला गया। बाकी सत्र साइन आउट कर दिए गए।" },
            { "password_changed.warning", "अगर आपने यह बदलाव नहीं किया है, तो अभी अपना पासवर्ड रीसेट करें और {supportAddress} पर ईमेल करें। आपका पासवर्ड जानने वाला कोई भी व्यक्ति आपकी कनेक्ट की गई मशीनें चला सकता है।" },
            { "machine_enrolled.subject", "Mux Cloud से नई मशीन कनेक्ट हुई: {machineName}" },
            { "machine_enrolled.preheader", "अभी-अभी आपके खाते से एक मशीन कनेक्ट हुई है।" },
            { "machine_enrolled.heading", "एक नई मशीन कनेक्ट हुई" },
            { "machine_enrolled.intro", "आपके Mux Cloud खाते से एक मशीन कनेक्ट की गई है। आपके खाते में साइन इन किया हुआ कोई भी व्यक्ति अब उस पर mux इस्तेमाल कर सकता है, जिसमें टूल को मंज़ूरी देना भी शामिल है।" },
            { "machine_enrolled.field_machine", "मशीन" },
            { "machine_enrolled.field_host", "होस्ट" },
            { "machine_enrolled.field_system", "सिस्टम" },
            { "machine_enrolled.field_ip", "स्रोत IP" },
            { "machine_enrolled.field_when", "कब" },
            { "machine_enrolled.warning", "यह आप नहीं थे? अभी मशीन रद्द करें और अपना पासवर्ड बदलें।" },
            { "machine_enrolled.button", "मशीन की समीक्षा करें" },
            { "machine_revoked.subject", "Mux Cloud से मशीन हटाई गई: {machineName}" },
            { "machine_revoked.preheader", "जब तक यह फिर से साइन इन नहीं करती, यह कनेक्ट नहीं हो सकती।" },
            { "machine_revoked.heading", "एक मशीन रद्द की गई" },
            { "machine_revoked.body", "{machineName} को रद्द कर दिया गया है और आपके Mux Cloud खाते से डिस्कनेक्ट कर दिया गया है। इसे फिर से रिमोट तरीके से इस्तेमाल करने के लिए, उस मशीन पर mux से Mux Cloud में साइन इन करें।" },
            { "tenant_invitation.subject", "{invitedBy} ने आपको Mux Cloud पर {tenantName} में आमंत्रित किया है" },
            { "tenant_invitation.preheader", "{role} के रूप में जुड़ें।" },
            { "tenant_invitation.heading", "आपको {tenantName} में आमंत्रित किया गया है" },
            { "tenant_invitation.body", "{invitedBy} ने आपको Mux Cloud पर {tenantName} में {role} के रूप में शामिल होने के लिए आमंत्रित किया है। इस ईमेल पते से साइन इन करें या खाता बनाएँ, फिर आमंत्रण स्वीकार करें।" },
            { "tenant_invitation.button", "आमंत्रण देखें" },
            { "tenant_invitation.expiry", "यह आमंत्रण {days} दिनों में समाप्त हो जाएगा। अगर आपको इसकी उम्मीद नहीं थी, तो आप इस ईमेल को अनदेखा कर सकते हैं।" },
            { "account_deleted.subject", "आपका Mux Cloud खाता हटा दिया गया" },
            { "account_deleted.preheader", "आपकी मशीनें डिस्कनेक्ट कर दी गईं और आपके खाते का डेटा हटा दिया गया।" },
            { "account_deleted.heading", "आपका खाता हटा दिया गया" },
            { "account_deleted.body", "आपका Mux Cloud खाता और उसकी मशीन सूची हटा दी गई है, और हर मशीन डिस्कनेक्ट कर दी गई है। Mux Cloud ने कभी बातचीत सेव नहीं की; वह आपकी मशीनों पर ही है।" },
            { "account_deleted.support", "अगर आपने यह अनुरोध नहीं किया था, तो {supportAddress} पर ईमेल करें।" },
            { "admin_test.subject", "Mux Cloud टेस्ट ईमेल" },
            { "admin_test.preheader", "ईमेल डिलीवरी काम कर रही है।" },
            { "admin_test.heading", "ईमेल डिलीवरी काम कर रही है" },
            { "admin_test.body", "यह Mux Cloud का एक टेस्ट संदेश है। अगर आप इसे पढ़ पा रहे हैं, तो आउटगोइंग ईमेल सही तरीके से कॉन्फ़िगर है।" },
            { "admin_test.field_node", "नोड" },
            { "admin_test.field_provider", "प्रोवाइडर" },
            { "admin_test.field_sent", "भेजा गया" }
        };
    }
}
