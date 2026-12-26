namespace Bit.Core.Partner;

/// <summary>
/// Email services that anyone can join. Trusting one for a business would let it take over strangers' accounts.
/// </summary>
/// <remarks>The list cannot be complete, so whoever confirms a domain still has to look at it.</remarks>
public static class PublicEmailDomains
{
    private static readonly HashSet<string> _domains = new(StringComparer.OrdinalIgnoreCase)
    {
        "aim.com", "aol.com", "aol.co.uk", "blueyonder.co.uk", "bt.com", "btinternet.com", "btopenworld.com",
        "duck.com", "ee.co.uk", "email.com", "fastmail.com", "fastmail.fm", "fsmail.net", "gmail.com", "gmx.com",
        "gmx.co.uk", "gmx.de", "gmx.net", "googlemail.com", "hey.com", "hotmail.com", "hotmail.co.uk", "hotmail.fr",
        "hushmail.com", "icloud.com", "inbox.com", "live.com", "live.co.uk", "live.ie", "lineone.net", "mac.com",
        "mail.com", "mail.ru", "mailinator.com", "me.com", "msn.com", "ntlworld.com", "o2.co.uk", "orange.net",
        "outlook.com", "outlook.co.uk", "outlook.ie", "passmail.net", "plus.com", "plusnet.com", "pm.me",
        "privaterelay.appleid.com", "proton.me", "protonmail.ch", "protonmail.com", "qq.com", "rocketmail.com",
        "sky.com", "supanet.com", "talk21.com", "talktalk.net", "tiscali.co.uk", "tuta.com", "tutanota.com",
        "virgin.net", "virginmedia.com", "vodafone.net", "web.de", "yahoo.com", "yahoo.co.uk", "yahoo.fr",
        "yahoo.ie", "yandex.com", "yandex.ru", "ymail.com", "zen.co.uk", "zoho.com", "zohomail.com", "zohomail.eu",
    };

    public static bool Contains(string domain) => _domains.Contains(domain.Trim());
}
