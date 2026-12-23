using HtmlAgilityPack;
using MimeKit;
using MimeKit.Utils;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace HardMail
{
    internal class EmailUtil
    {
        internal static string Raw(string from)
        {
            return Strip(from);
        }

        // this does not handle multiple emails
        internal static string Strip(string addressy)
        {
            if (addressy == null || addressy.IndexOf("<") < 0)
                return addressy;
            var s = addressy.IndexOf('<');
            var e = addressy.IndexOf('>');
            if (e > s)
                return addressy.Substring(s + 1, e - s - 1);
            return addressy;
        }

        internal static string ParseOut(string str, string sep)
        {
            int i = str.IndexOf(sep);
            if (i < 0)
                return str;
            if (sep == "<")
                sep = ">";
            int j = str.IndexOf(sep, i + 1);
            if (j < 0)
                return str;
            return str.Substring(i + 1, j - i - 1);
        }

        internal static object FixEmail(string text)
        {
            string name = ParseOut(text, "\"");
            string email = ParseOut(text, "<");
            if (email.LastIndexOf('.') > email.IndexOf('@'))
                return email;
            if (email.IndexOf('@') > 0)
                if (!(email.LastIndexOf('.') > email.IndexOf('@')))
                    return null;
            return new AddressBookTable().GetEmail(name);
        }

        internal static bool ValidTo(PkeeMail pkee)
        {
            if (!string.IsNullOrEmpty(pkee.to))
                return true;
            if (!string.IsNullOrEmpty(pkee.cc))
                return true;
            if (!string.IsNullOrEmpty(pkee.bcc))
                return true;
            return false;
        }

        internal static List<string> SplitAddressEntries(string text, bool mergeUnquotedNames = false)
        {
            var rawParts = new List<string>();
            if (string.IsNullOrWhiteSpace(text))
                return rawParts;

            bool inQuotes = false;
            int angleDepth = 0;
            int start = 0;

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '"' && (i == 0 || text[i - 1] != '\\'))
                    inQuotes = !inQuotes;
                else if (!inQuotes && c == '<')
                    angleDepth++;
                else if (!inQuotes && c == '>' && angleDepth > 0)
                    angleDepth--;
                else if (!inQuotes && angleDepth == 0 && (c == ',' || c == ';'))
                {
                    string part = text.Substring(start, i - start).Trim();
                    if (part.Length > 0)
                        rawParts.Add(part);
                    start = i + 1;
                }
            }

            string tail = text.Substring(start).Trim();
            if (tail.Length > 0)
                rawParts.Add(tail);

            if (!mergeUnquotedNames || rawParts.Count < 2)
                return rawParts;

            // Merge legacy unquoted display names containing commas, e.g.:
            // "Smith, John<john@example.com>" -> ["Smith", "John<john@example.com>"]
            var merged = new List<string>();
            var pendingPrefix = new List<string>();

            foreach (var part in rawParts)
            {
                bool hasAngleEmail = HasAngleBracketEmail(part);
                bool hasAt = part.IndexOf('@') >= 0;

                if (!hasAt && part.IndexOf('<') < 0)
                {
                    pendingPrefix.Add(part);
                }
                else if (hasAngleEmail && pendingPrefix.Count > 0)
                {
                    pendingPrefix.Add(part);
                    merged.Add(string.Join(", ", pendingPrefix));
                    pendingPrefix.Clear();
                }
                else
                {
                    if (pendingPrefix.Count > 0)
                    {
                        merged.AddRange(pendingPrefix);
                        pendingPrefix.Clear();
                    }
                    merged.Add(part);
                }
            }

            if (pendingPrefix.Count > 0)
                merged.AddRange(pendingPrefix);

            return merged;
        }

        private static bool HasAngleBracketEmail(string text)
        {
            int lt = text.LastIndexOf('<');
            int gt = text.LastIndexOf('>');
            if (lt < 0 || gt <= lt)
                return false;
            int at = text.IndexOf('@', lt + 1, gt - lt - 1);
            return at > lt + 1 && at < gt - 1;
        }

        internal static string ExtractEmailAddress(string entry)
        {
            if (string.IsNullOrWhiteSpace(entry))
                return string.Empty;

            string trimmed = entry.Trim();
            int lt = trimmed.LastIndexOf('<');
            int gt = trimmed.LastIndexOf('>');
            string candidate = (lt >= 0 && gt > lt)
                ? trimmed.Substring(lt + 1, gt - lt - 1).Trim()
                : trimmed.Trim('"', '\'', ' ');

            int at = candidate.IndexOf('@');
            if (at <= 0 || at >= candidate.Length - 1)
                return string.Empty;

            return candidate;
        }

        internal static string FormatAddressForCompose(string entry)
        {
            if (string.IsNullOrWhiteSpace(entry))
                return string.Empty;

            string trimmed = entry.Trim();
            int lt = trimmed.LastIndexOf('<');
            int gt = trimmed.LastIndexOf('>');
            if (lt > 0 && gt > lt)
            {
                string name = trimmed.Substring(0, lt).Trim();
                string addrPart = trimmed.Substring(lt, gt - lt + 1).Trim();
                bool alreadyQuoted = name.Length >= 2 && name[0] == '"' && name[name.Length - 1] == '"';
                if (!alreadyQuoted && (name.IndexOf(',') >= 0 || name.IndexOf(';') >= 0))
                    return $"\"{name.Replace("\"", "")}\"{addrPart}";
            }

            return trimmed;
        }

        internal static (string to, string cc) BuildReplyAllRecipients(PkeeMail original, params string[] selfAddresses)
        {
            if (original == null)
                return (string.Empty, string.Empty);

            var selfSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void AddSelf(string value)
            {
                foreach (var entry in SplitAddressEntries(value, mergeUnquotedNames: true))
                {
                    var email = ExtractEmailAddress(entry);
                    if (!string.IsNullOrEmpty(email))
                        selfSet.Add(email);
                }
            }

            AddSelf(original.received_by);
            if (selfAddresses != null)
            {
                foreach (var self in selfAddresses)
                    AddSelf(self);
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var toList = new List<string>();
            var ccList = new List<string>();

            void Collect(string header, List<string> target)
            {
                foreach (var entry in SplitAddressEntries(header, mergeUnquotedNames: true))
                {
                    var email = ExtractEmailAddress(entry);
                    if (string.IsNullOrEmpty(email))
                        continue;
                    if (selfSet.Contains(email))
                        continue;
                    if (seen.Add(email))
                        target.Add(email);
                }
            }

            Collect(original.from, toList);
            Collect(original.to, toList);
            Collect(original.cc, ccList);

            // If filtering out self removed every recipient (e.g. an email to oneself),
            // fall back to the original sender so To isn't left empty.
            if (toList.Count == 0 && ccList.Count == 0 && !string.IsNullOrWhiteSpace(original.from))
            {
                foreach (var entry in SplitAddressEntries(original.from, mergeUnquotedNames: true))
                {
                    var email = ExtractEmailAddress(entry);
                    if (!string.IsNullOrEmpty(email) && seen.Add(email))
                        toList.Add(email);
                }
                if (toList.Count == 0)
                    toList.Add(FormatAddressForCompose(original.from));
            }

            return (string.Join(", ", toList), string.Join(", ", ccList));
        }

        internal static void AddRecipients(InternetAddressList target, string addresses, Func<string, string> lookupName = null)
        {
            if (target == null || string.IsNullOrWhiteSpace(addresses))
                return;

            lookupName ??= addr => Reggy.GetStringValue($"{addr}.name");
            foreach (var raw in SplitAddressEntries(addresses))
            {
                var addr = ExtractEmailAddress(raw);
                if (string.IsNullOrEmpty(addr))
                    continue;
                string name = lookupName(addr);
                target.Add(new MailboxAddress(name, addr));
            }
        }

        private static readonly Regex DataImageRegex = new Regex(
            @"^data:(image/[a-zA-Z0-9.+-]+)(?:;[^;,]*)*;base64,(.+)$",
            RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

        internal static void SetHtmlBodyWithInlineImages(BodyBuilder builder, string html)
        {
            if (string.IsNullOrEmpty(html) ||
                html.IndexOf("data:image/", StringComparison.OrdinalIgnoreCase) < 0)
            {
                builder.HtmlBody = html;
                return;
            }

            var doc = new HtmlDocument();
            doc.LoadHtml(html);

            var imgNodes = doc.DocumentNode.SelectNodes("//img[@src]");
            if (imgNodes == null || imgNodes.Count == 0)
            {
                builder.HtmlBody = html;
                return;
            }

            var cidByDataUri = new Dictionary<string, string>(StringComparer.Ordinal);
            bool modified = false;
            int imageIndex = 0;

            foreach (var img in imgNodes)
            {
                string rawSrc = img.GetAttributeValue("src", null);
                if (string.IsNullOrEmpty(rawSrc))
                    continue;

                string src = HtmlEntity.DeEntitize(rawSrc).Trim();
                var match = DataImageRegex.Match(src);
                if (!match.Success)
                    continue;

                if (cidByDataUri.TryGetValue(src, out string existingCid))
                {
                    img.SetAttributeValue("src", $"cid:{existingCid}");
                    modified = true;
                    continue;
                }

                try
                {
                    string mimeType = match.Groups[1].Value.ToLowerInvariant();
                    string base64Data = Regex.Replace(match.Groups[2].Value, @"\s+", string.Empty);
                    byte[] imageBytes = Convert.FromBase64String(base64Data);

                    imageIndex++;
                    string ext = GetImageExtension(mimeType);
                    string fileName = $"image{imageIndex}.{ext}";

                    var contentType = ContentType.Parse(mimeType);
                    contentType.Name = fileName;

                    var resource = builder.LinkedResources.Add(fileName, imageBytes, contentType);
                    resource.ContentId = MimeUtils.GenerateMessageId();
                    resource.ContentDisposition = new ContentDisposition(ContentDisposition.Inline)
                    {
                        FileName = fileName
                    };
                    if (resource is MimePart mimePart)
                        mimePart.ContentTransferEncoding = ContentEncoding.Base64;

                    cidByDataUri[src] = resource.ContentId;
                    img.SetAttributeValue("src", $"cid:{resource.ContentId}");
                    modified = true;
                }
                catch (Exception ex)
                {
                    Logger.Instance.Error($"Failed to convert inline data URI image to CID attachment: {ex.Message}");
                }
            }

            builder.HtmlBody = modified ? doc.DocumentNode.OuterHtml : html;
        }

        private static string GetImageExtension(string mimeType)
        {
            return mimeType switch
            {
                "image/jpeg" or "image/pjpeg" => "jpg",
                "image/png" => "png",
                "image/gif" => "gif",
                "image/webp" => "webp",
                "image/bmp" => "bmp",
                "image/svg+xml" => "svg",
                "image/x-icon" or "image/vnd.microsoft.icon" => "ico",
                "image/tiff" => "tif",
                _ => "img"
            };
        }
    }
}