using System;
using System.Text;

namespace QrCodeGenerator.Core
{
    public enum WifiSecurity { Wpa, Wep, None }

    /// <summary>Builds the text stored in a QR code for each kind of content. Each method throws ArgumentException with a plain message for bad input.</summary>
    public static class Payloads
    {
        public static string Text(string text)
        {
            if (string.IsNullOrEmpty(text)) throw new ArgumentException("Type or paste the text or web address first.");
            return text;
        }

        /// <summary>Escapes \ ; , : and " with a backslash, as the WIFI: format requires.</summary>
        public static string EscapeWifi(string value)
        {
            var sb = new StringBuilder();
            foreach (var c in value)
            {
                if (c == '\\' || c == ';' || c == ',' || c == ':' || c == '"') sb.Append('\\');
                sb.Append(c);
            }
            return sb.ToString();
        }

        public static string Wifi(string ssid, string password, WifiSecurity security, bool hidden)
        {
            if (string.IsNullOrEmpty(ssid)) throw new ArgumentException("Enter the network name.");
            var sb = new StringBuilder("WIFI:T:");
            sb.Append(security == WifiSecurity.Wpa ? "WPA" : security == WifiSecurity.Wep ? "WEP" : "nopass");
            sb.Append(";S:").Append(EscapeWifi(ssid)).Append(';');
            if (security != WifiSecurity.None)
            {
                if (string.IsNullOrEmpty(password)) throw new ArgumentException("Enter the password, or choose \"No password\".");
                sb.Append("P:").Append(EscapeWifi(password)).Append(';');
            }
            sb.Append("H:").Append(hidden ? "true" : "false").Append(";;");
            return sb.ToString();
        }

        /// <summary>Escapes \ ; , : with a backslash (MECARD).</summary>
        public static string EscapeMecard(string value)
        {
            var sb = new StringBuilder();
            foreach (var c in value)
            {
                if (c == '\\' || c == ';' || c == ',' || c == ':') sb.Append('\\');
                sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>Escapes \ ; , and line breaks for a vCard 3.0 text value.</summary>
        public static string EscapeVCard(string value)
        {
            var sb = new StringBuilder();
            foreach (var c in value.Replace("\r\n", "\n").Replace('\r', '\n'))
            {
                if (c == '\\' || c == ';' || c == ',') sb.Append('\\').Append(c);
                else if (c == '\n') sb.Append("\\n");
                else sb.Append(c);
            }
            return sb.ToString();
        }

        private static string OneLine(string s) => (s ?? "").Replace("\r", " ").Replace("\n", " ").Trim();

        private static void NeedName(string first, string last)
        {
            if (string.IsNullOrWhiteSpace(first) && string.IsNullOrWhiteSpace(last)) throw new ArgumentException("Enter a first or last name.");
        }

        public static string Mecard(string first, string last, string phone, string email, string org, string url)
        {
            NeedName(first, last);
            var sb = new StringBuilder("MECARD:");
            // N is "Last,First": the comma is the separator, so each part is escaped on its own.
            sb.Append("N:").Append(EscapeMecard(OneLine(last)));
            if (!string.IsNullOrWhiteSpace(first)) sb.Append(',').Append(EscapeMecard(OneLine(first)));
            sb.Append(';');
            if (!string.IsNullOrWhiteSpace(phone)) sb.Append("TEL:").Append(EscapeMecard(OneLine(phone))).Append(';');
            if (!string.IsNullOrWhiteSpace(email)) sb.Append("EMAIL:").Append(EscapeMecard(OneLine(email))).Append(';');
            if (!string.IsNullOrWhiteSpace(org)) sb.Append("ORG:").Append(EscapeMecard(OneLine(org))).Append(';');
            if (!string.IsNullOrWhiteSpace(url)) sb.Append("URL:").Append(EscapeMecard(OneLine(url))).Append(';');
            sb.Append(';');
            return sb.ToString();
        }

        public static string VCard(string first, string last, string phone, string email, string org, string url)
        {
            NeedName(first, last);
            var sb = new StringBuilder();
            sb.Append("BEGIN:VCARD\r\nVERSION:3.0\r\n");
            sb.Append("N:").Append(EscapeVCard(OneLine(last))).Append(';').Append(EscapeVCard(OneLine(first))).Append(";;;\r\n");
            sb.Append("FN:").Append(EscapeVCard((OneLine(first) + " " + OneLine(last)).Trim())).Append("\r\n");
            if (!string.IsNullOrWhiteSpace(org)) sb.Append("ORG:").Append(EscapeVCard(OneLine(org))).Append("\r\n");
            if (!string.IsNullOrWhiteSpace(phone)) sb.Append("TEL:").Append(EscapeVCard(OneLine(phone))).Append("\r\n");
            if (!string.IsNullOrWhiteSpace(email)) sb.Append("EMAIL:").Append(EscapeVCard(OneLine(email))).Append("\r\n");
            if (!string.IsNullOrWhiteSpace(url)) sb.Append("URL:").Append(OneLine(url)).Append("\r\n");
            sb.Append("END:VCARD");
            return sb.ToString();
        }

        /// <summary>Percent-encodes UTF-8 bytes, keeping only A-Z a-z 0-9 - . _ ~ (RFC 3986 unreserved).</summary>
        public static string PercentEncode(string value)
        {
            var sb = new StringBuilder();
            foreach (var b in new UTF8Encoding(false).GetBytes(value))
            {
                var c = (char)b;
                if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-' || c == '.' || c == '_' || c == '~') sb.Append(c);
                else sb.Append('%').Append(b.ToString("X2"));
            }
            return sb.ToString();
        }

        public static string Email(string address, string subject, string body)
        {
            address = (address ?? "").Trim();
            var at = address.IndexOf('@');
            if (at < 1 || at != address.LastIndexOf('@') || at == address.Length - 1 || address.IndexOfAny(new[] { ' ', ',', ';', '?', '&', '<', '>' }) >= 0)
                throw new ArgumentException("Enter one email address, such as name@example.com.");
            var sb = new StringBuilder("mailto:").Append(address);
            var sep = '?';
            if (!string.IsNullOrEmpty(subject)) { sb.Append(sep).Append("subject=").Append(PercentEncode(subject)); sep = '&'; }
            if (!string.IsNullOrEmpty(body)) sb.Append(sep).Append("body=").Append(PercentEncode(body.Replace("\r\n", "\n").Replace("\n", "\r\n")));
            return sb.ToString();
        }

        /// <summary>tel: URI. Keeps digits and a leading +; spaces, dashes, dots and brackets are dropped.</summary>
        public static string Phone(string number)
        {
            var sb = new StringBuilder();
            var digits = 0;
            foreach (var c in (number ?? "").Trim())
            {
                if (c >= '0' && c <= '9') { sb.Append(c); digits++; }
                else if (c == '+' && sb.Length == 0) sb.Append(c);
                else if (c == ' ' || c == '-' || c == '.' || c == '(' || c == ')') continue;
                else throw new ArgumentException("A phone number can only have digits, a leading +, spaces, dashes, dots and brackets.");
            }
            if (digits < 3) throw new ArgumentException("Enter a phone number.");
            return "tel:" + sb;
        }
    }
}
