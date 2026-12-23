using System;
using System.Diagnostics;


namespace HardMail
{
    // https://platform.openai.com/docs/guides/rate-limits/usage-tiers?context=tier-one

    // https://apidog.com/help/best-practices/how-to-calculate-tokens-and-costs

    internal class EmailProcessor
    {
        // https://dotnetfiddle.net/8FS5yL
        internal static bool YouGotMail(PkeeMail email)
        {
            if (email.from.Equals(email.received_by)) // TODO beware name and <> brackets
            {
                Debug.WriteLine("ignore Sent email! " + email.from);
                return false;
            }

            // var ffffer = Langwage.EncryptedSubjectLine;
            if (string.IsNullOrEmpty(email.html) && !string.IsNullOrEmpty(email.text) && email.subject.IndexOf(Langwage.EncryptedSubjectLine) > -1)
            {
                // it's encrypted, check if their key is included
                var tokens = email.text.Split($"{Langwage.MyPubKey}:");
                if (tokens.Length == 2)
                {
                    email.text = tokens[0].TrimEnd(); // get rid of the key part before we try to decrypt
                    var theirpublickey = tokens[1];
                    Reggy.SetValue($"{EmailUtil.Raw(email.from)}.public", theirpublickey); // TODO nov 22 why the was ".public" missing
                }

                var decrypted = BouncyCastleECIES.Decrypt(EmailUtil.Raw(email.received_by), EmailUtil.Raw(email.from), email.text);
                if (!string.IsNullOrEmpty(decrypted))
                {
                    // find the bar
                    int bar = -1;
                    for (int i = 0; i < decrypted.Length && i < 9 && bar < 0; i++)
                        if (decrypted[i] == '|')
                            bar = i;

                    // bar must be there, cause I put it there
                    int sublen = int.Parse(decrypted.Substring(0, bar));
                    if (sublen > 0)
                        email.subject = decrypted.Substring(bar + 1, sublen);
                    else
                        email.subject = string.Empty;
                    email.html = decrypted.Substring(bar + 1 + sublen);

                }
            }

            string keyfinder = $"{Langwage.FreeAIPoweredEmail}. {Langwage.MyPubKey}:"; // this must match what was sent
                                                                                       // ml = _IPoweredEmail, $"{Langwage.FreeAIPoweredEmail}. {Langwage.MyKey}:{myPublicKey};{_pkee.from};");
                                                                                       // TODO repeat this code in case multiple lines have keys (because of replies)
            var start = email.html == null ? -1 : email.html.IndexOf(keyfinder);
            if (start < 0)
            {
                keyfinder = $"{Langwage.FreeAIPoweredEmail}. {Langwage.Omfg}:"; // this is IMPOSSIBLE, where did the 'Pub' part go?????????
                start = email.html == null ? -1 : email.html.IndexOf(keyfinder);
            }
            if (start > 0)
            {
                start += keyfinder.Length;
                var end = email.html.IndexOf("=", start);
                string from = FindFrom(start, keyfinder.Length, email.html);

                // TODO if from is found, make sure it isn't myself
                // TODO check to see if there are more keys

                if (end > 0)
                {
                    string key = email.html.Substring(start, end - start + 1).Trim();
                    Debug.WriteLine($"{key}");
                    if (!email.subject.ToLower().StartsWith("re:"))
                    {
                        // try to avoid a reply that includes MY key instead of THEIR key
                        Reggy.SetValue(EmailUtil.Raw(email.from) + ".public", key);
                    }
                }
            }

            email.html = HATHelper.CleanHtml(Util.QuickCleanHtml(email.html));
            email.subject = HATHelper.CleanText(email.subject);
            email.text = HATHelper.Html2Text(email.html);

            email.folder = EmailsTable.Inbox;
            if (new EmailsTable().InsertReceivedEmail(email, EmailsTable.Inbox))
            {
                EmailListControl.Instance.AddEmail2List(email, false, mailbox: EmailsTable.Inbox);
                EmailListControl.Instance.OptimizeSizesSoon();
                return true;
            }
            return false;
        }

        internal static string FindFrom(int start, int keyfinderlen, string html)
        {
            if (start > 0)
            {
                start += keyfinderlen;
                var end = html.IndexOf("=", start);

                var colon = html.IndexOf(";", end);
                string from = null;
                if (colon > 0)
                {
                    // found their email
                    var semi = html.IndexOf(";", colon + 1);
                    from = html.Substring(colon + 1, semi - colon - 1);
                    Logger.Instance.Info("from " + from);
                    return from;
                }
            }
            return null;
        }

        // returns true if this is not already in the database
        internal static bool YouGotSpam(PkeeMail email)
        {
            if (new EmailsTable().InsertReceivedEmail(email, EmailsTable.Spam))
                return true;
            return false;
        }

        internal async void ProcessWithAI(PkeeMail pkee, EmailView parent)
        {
            if (pkee.ai || string.IsNullOrEmpty(pkee.text) || pkee.text.Length < 256)
                return;
            int powered = pkee.text.IndexOf("Powered by myezinbox");
            if (powered > 0)
                return;
            if (!SetupControl.AIReady())
                return;
            if (!parent.TryBeginAIRequest())
                return;
            try
            {
                parent._emailTop.SetAIBusy(true);
                if (string.IsNullOrEmpty(pkee.html) && string.IsNullOrEmpty(pkee.text))
                    new EmailsTable().LoadHtmlAndText(pkee);

                string results = await (await AiService.CreateAsync()).ProcessEmail(pkee.text);


                if (parent.IsLoaded)
                    parent.AIDone(pkee, results);
            }
            catch (Exception ex)
            {
                Logger.Instance.Error("Failed to get AI's attention, check your account and try again later " + ex.Message);
                return;
            }
            finally
            {
                parent.EndAIRequest();
            }
        }

        internal static PkeeMail EncryptionHelper(PkeeMail _pkee)
        {
            var enabled = Reggy.GetBoolValue($"{_pkee.from}.encryp", true);

            string myPublicKey = BouncyCastleECIES.VerifyMyKey(_pkee.from, EmailUtil.Raw(_pkee.to));
            string myPrivateKey = PassMan.Decode(Reggy.GetStringValue($"{_pkee.from}.private"));

            object theirPublicKey = Reggy.GetStringValue($"{EmailUtil.Raw(_pkee.to)}.public"); // returns null if doesn't exist // TODO does not support multiple emails


            // cannot encrypt unless we have exchanged public keys (single recipient only)
            // TODO pull their public key off incoming email or send them a key-only email
            bool singleRecipient = !string.IsNullOrEmpty(_pkee.to)
                && !_pkee.to.Contains(',')
                && string.IsNullOrEmpty(_pkee.cc)
                && string.IsNullOrEmpty(_pkee.bcc);
            var wehavetheirpubkey = theirPublicKey != null && (theirPublicKey as string).Length > 10;


            if (enabled && singleRecipient && wehavetheirpubkey && myPublicKey != null && myPrivateKey != null) // && !string.IsNullOrEmpty(theirPublicKey as string))
            {
                // go ahead an encrypted it
                var subject = _pkee.subject;
                _pkee.subject = $"{Langwage.EncryptedSubjectLine} {Langwage.DownloadAt}";
                var encrypted = $"{subject.Length}|{subject}{_pkee.html}";
                _pkee.text = BouncyCastleECIES.Encrypt(myPrivateKey, theirPublicKey as string, encrypted);
                string mykey = $"{Langwage.MyPubKey}:{myPublicKey}";
                _pkee.text += $"\r\n{mykey}";
                _pkee.html = null;
            }
            else // if (!enabled)
            {
                // if they don't have hardmail, should we bother with the key? TODO

                // this must match what we look for later
                // attach our public key
                _pkee.html = _pkee.html.Replace(Langwage.FreeAIPoweredEmail, $"{Langwage.FreeAIPoweredEmail}. {Langwage.MyPubKey}:{myPublicKey};{_pkee.from};");

                // if they ffffed up the signature then no key, ffff em
            }
            return _pkee;
        }

        internal static void TestEncryption()
        {
            var pkee = new PkeeMail();
            pkee.from = "alice@email.com";
            pkee.to = "bob@email.com"; // bob's public key is in Addressbook
            pkee.subject = "foobar";
            pkee.html = $"<p>hello</p>{Langwage.FreeAIPoweredEmail}";

            pkee = EncryptionHelper(pkee);


            // e.g. Alice's public key: BE+C3CajzG8oOjAjwsaTuQ3113Oc/KwqeHA7cytuBSISYPbYRQXmAqb8aBpXan4hXu1X/keM4l2CZ46ENyR9B5I=
            // e.g. Bob's public key: BFre2pnZg+gzph5q8ILwDPaPXfX45wUbMndpa9jcUbmgmeOkNOpS2MgJoP8wB2fECVgshOhA1Cv7bczSRDa5U+Y=

        }

    }
}
