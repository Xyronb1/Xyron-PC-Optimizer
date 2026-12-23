using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;

namespace Xyron.Modules
{
    /// <summary>
    /// Writes an autounattend.xml for a clean install. Setup's hardware checks stay on and the disk is always chosen by hand.
    /// </summary>
    public static class Unattend
    {
        private static readonly XNamespace U = "urn:schemas-microsoft-com:unattend";
        private static readonly XNamespace W = "http://schemas.microsoft.com/WMIConfig/2002/State";
        private static readonly string[] Reserved = { "administrator", "guest", "defaultaccount", "system", "none", "con", "prn", "aux", "nul", "wdagutilityaccount" };

        public static bool IsValidUser(string name)
        {
            return !string.IsNullOrWhiteSpace(name) && name == name.Trim() && name.Length <= 20 && !name.EndsWith(".", StringComparison.Ordinal)
                && name.All(c => !char.IsControl(c) && "\"/\\[]:;|=,+*?<>@%&^!'".IndexOf(c) < 0)
                && !Reserved.Contains(name.ToLowerInvariant());
        }

        /// <param name="keyboard">Keyboard in "041f:0000041f" form.</param>
        public static string Build(string user, string uiLanguage, string locale, string keyboard, string timeZone)
        {
            if (!IsValidUser(user)) throw new ArgumentException("Invalid user name");
            Func<string, object[], XElement> comp = (name, content) => new XElement(U + "component",
                new XAttribute("name", name), new XAttribute("processorArchitecture", "amd64"), new XAttribute("publicKeyToken", "31bf3856ad364e35"),
                new XAttribute("language", "neutral"), new XAttribute("versionScope", "nonSxS"), content);
            object[] intl = { new XElement(U + "InputLocale", keyboard), new XElement(U + "SystemLocale", locale), new XElement(U + "UILanguage", uiLanguage), new XElement(U + "UserLocale", locale) };

            var doc = new XDocument(new XDeclaration("1.0", "utf-8", null),
                new XElement(U + "unattend", new XAttribute(XNamespace.Xmlns + "wcm", W),
                    new XElement(U + "settings", new XAttribute("pass", "windowsPE"),
                        comp("Microsoft-Windows-International-Core-WinPE", new object[] { new XElement(U + "SetupUILanguage", new XElement(U + "UILanguage", uiLanguage)), intl }),
                        comp("Microsoft-Windows-Setup", new object[] { new XElement(U + "UserData", new XElement(U + "AcceptEula", "true")) })),
                    new XElement(U + "settings", new XAttribute("pass", "oobeSystem"),
                        comp("Microsoft-Windows-International-Core", intl),
                        comp("Microsoft-Windows-Shell-Setup", new object[]
                        {
                            new XElement(U + "TimeZone", timeZone),
                            new XElement(U + "OOBE", new XElement(U + "HideEULAPage", "true"), new XElement(U + "HideOnlineAccountScreens", "true"), new XElement(U + "ProtectYourPC", "1")),
                            new XElement(U + "UserAccounts", new XElement(U + "LocalAccounts",
                                new XElement(U + "LocalAccount", new XAttribute(W + "action", "add"),
                                    new XElement(U + "Password", new XElement(U + "Value", ""), new XElement(U + "PlainText", "true")),
                                    new XElement(U + "DisplayName", user), new XElement(U + "Group", "Administrators"), new XElement(U + "Name", user)))),
                            // The account starts without a password; Windows asks for a new one at the next sign-in.
                            new XElement(U + "FirstLogonCommands", new XElement(U + "SynchronousCommand", new XAttribute(W + "action", "add"),
                                new XElement(U + "Order", "1"), new XElement(U + "CommandLine", "net user \"" + user + "\" /logonpasswordchg:yes")))
                        }))));
            return doc.Declaration + Environment.NewLine + doc;
        }
    }
}
