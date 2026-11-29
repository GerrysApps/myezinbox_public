namespace HardMail
{
    internal static class PassMan
    {
        internal static void Save(string address, string password)
        {
            int i = 1;
            Codec codec = new Codec($"HardMailAI.{address}.{i}");
            var encrypted = codec.Encrypt(password);
            Reggy.SetValue($"{address}.password", encrypted);
        }

        internal static string Get(string address)
        {
            bool outlook = address.IndexOf("outlook.com") > 0 || address.IndexOf("live.com") > 0 || address.IndexOf("hotmail.com") > 0;
            if (outlook)
                return string.Empty;

            int i = 1;
            Codec codec = new Codec($"HardMailAI.{address}.{i}");
            var encrypted = Reggy.GetStringValue($"{address}.password");

            if (encrypted == null)
            {
                Logger.Instance.Error("why is this null " + address);
                return string.Empty;
            }
            if (encrypted.Length == 0)
                encrypted = Reggy.GetStringValue($"{address}.password") + "";

            if (encrypted.Length > 0)
            {
                var decrypted = codec.Decrypt(encrypted) + "";
                if (decrypted.Length > 0)
                    return decrypted;
                Logger.Instance.Error("Failed to decrypt password for " + address);
            }
            else
                Logger.Instance.Error("Failed to find password for " + address);
            return string.Empty;
        }

        // in order to share across computers salt needs to match, so be careful about changing
        internal static string Encode(string text)
        {
            int i = 2;
            Codec codec = new Codec($"HardMailAI.{i}");
            return codec.Encrypt(text);
        }

        internal static string Decode(string text)
        {
            int i = 2;
            Codec codec = new Codec($"HardMailAI.{i}");
            return codec.Decrypt(text);
        }
    }
}
