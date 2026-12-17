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