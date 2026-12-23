using Microsoft.Win32;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using YamlDotNet.Serialization;
using static HardMail.AddressBookControl;

namespace HardMail
{
    internal class Settings
    {
        // the bools are actually strings
        public Dictionary<string, string> Key2Value { get; set; } = new Dictionary<string, string>();

        public Dictionary<string, string> Addresses { get; set; } = new Dictionary<string, string>(); // email -> name,key
    }

    internal class SettingsExport
    {
        string desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);

        const string SettingsFile = "myezinbox.yaml";

        public List<string> ListofStrings;

        public Dictionary<string, string> DictionaryOfIntegers;

        internal void Export()
        {
            var filename = $"{desktopPath}\\{SettingsFile}";
            var serializer = new SerializerBuilder().Build();
            var settings = _Get();

            List<Hashtable> rows = new AddressBookTable().GetAll();
            foreach (Hashtable row in rows)
            {
                var contact = new Contact(row);
                if (string.IsNullOrEmpty(contact.email))
                    continue;
                if (!settings.Addresses.ContainsKey(contact.email))
                    settings.Addresses.Add(contact.email, $"{contact.name},{contact.key}");
            }

            var yaml = serializer.Serialize(settings);
            File.WriteAllText(filename, yaml);
            MessageBox.Show($"Settings have been saved to {filename}", "Done");
        }

        private Settings _Get()
        {
            Logger.Instance.Info("start export (get) op");
            string key;
            RegistryKey regkey = Reggy.get();
            var settings = new Settings();

            key = "apikey.0";
            settings.Key2Value.Add(key, regkey.GetValue(key, string.Empty) as string);
            key = "apikey.1";
            settings.Key2Value.Add(key, regkey.GetValue(key, string.Empty) as string);
            key = "apikey.2"; // jan.ai there is no key
            settings.Key2Value.Add(key, regkey.GetValue(key, string.Empty) as string);
            key = "apikey.3";
            settings.Key2Value.Add(key, regkey.GetValue(key, string.Empty) as string);
            key = "apikey.4";
            settings.Key2Value.Add(key, regkey.GetValue(key, string.Empty) as string);
            key = "openrouter.model";
            settings.Key2Value.Add(key, regkey.GetValue(key, string.Empty) as string);
            key = "openrouter.custom_model";
            settings.Key2Value.Add(key, regkey.GetValue(key, string.Empty) as string);

            //string tmp = "HardMailAI";
            //var encry = Reggy.GetStringValue("apikey");
            //Codec codec = new Codec($"{tmp}.apikey");
            //var key = codec.Decrypt(encry);

            // key = "apiorg";
            // settings.Key2Value.Add(key, regkey.GetValue(key, string.Empty) as string);
            key = "email.check.minutes";
            settings.Key2Value.Add(key, regkey.GetValue(key, string.Empty) as string);
            key = "compose.default";
            settings.Key2Value.Add(key, regkey.GetValue(key, string.Empty) as string);

            key = "emails";
            var emails = regkey.GetValue(key, string.Empty) as string;
            settings.Key2Value.Add(key, emails);

            var list = emails.Split(',');
            Logger.Instance.Info("start export (get) loop through emails...");
            foreach (var email in list)
            {
                Logger.Instance.Info($"export (get) {email}");
                key = $"{email}.encryp";
                var value = regkey.GetValue(key);
                var encryp = value == null ? "0" : "1";
                settings.Key2Value.Add(key, encryp);

                key = $"{email}.private";
                Save(key, regkey, settings.Key2Value);

                key = $"{email}.public";
                Save(key, regkey, settings.Key2Value);

                key = $"{email}.name";
                Save(key, regkey, settings.Key2Value);

                key = $"{email}.password";
                Save(key, regkey, settings.Key2Value);

                key = $"{email}.imap";
                Save(key, regkey, settings.Key2Value);
            }
            Logger.Instance.Info("export (get) done");
            return settings;
        }

        // TODO remove in 2025?
        internal static void moveregistryshitaround()
        {
            RegistryKey regkey = Reggy.get();
            var moved = regkey.GetValue("moved", null);
            if (moved != null)
                return;
            
            var emails = regkey.GetValue("emails", string.Empty) as string;
            Logger.Instance.Info("reorg emails...");

            var list = emails.Split(',');
            foreach (var email in list)
            {
                Logger.Instance.Info($"reorg {email} 1");
                var key = $"name.{email}";
                var goodkey = $"{email}.name";
                Logger.Instance.Info($"reorg {email} 2");
                Reggy.Move(regkey, key, goodkey);

                key = $"password.{email}";
                goodkey = $"{email}.password";
                Logger.Instance.Info($"reorg {email} 3");
                Reggy.Move(regkey, key, goodkey);

                key = $"imap.{email}";
                goodkey = $"{email}.imap";
                Logger.Instance.Info($"reorg {email} 4");
                Reggy.Move(regkey, key, goodkey);
                Logger.Instance.Info($"reorg {email} 5");
            }

            Logger.Instance.Info("reorg registry done");
            regkey.SetValue("moved", "true");
        }

        private void Save(string key, RegistryKey regkey, Dictionary<string, string> key2Value)
        {
            var val = regkey.GetValue(key) as string;
            if (!string.IsNullOrEmpty(val))
                key2Value.Add(key, val);
        }

        internal void Import()
        {
            var filename = $"{desktopPath}\\{SettingsFile}";
            if (!File.Exists(filename))
            {
                MessageBox.Show($"{filename} not found", "Error");
                return;
            }

            MessageBoxResult result = MessageBox.Show($"Imported settings may overwrite some existing settings. Your good with that?",
                          "Please confirm",
                          MessageBoxButton.YesNo,
                          MessageBoxImage.Question);
            if (result != MessageBoxResult.Yes)
                return;

            Logger.Instance.Info("Import settings start...");
            var deserializer = new DeserializerBuilder().Build();
            var yaml = File.ReadAllText(filename);

            var settings = deserializer.Deserialize<Settings>(yaml); // this blows up if the yaml doesn't have an expected field...
            var existing = _Get();

            RegistryKey regkey = Reggy.get();
            var emails = regkey.GetValue("emails", string.Empty) as string;

            string incoming;
            if (settings.Key2Value.ContainsKey("emails"))
            {
                incoming = settings.Key2Value["emails"];
                if (!incoming.Equals(emails))
                    regkey.SetValue("emails", Merge(incoming, emails));
            }
            else
                return;

            Logger.Instance.Info("Import settings, emails...");
            string key;
            var list = incoming.Split(",");
            foreach (var email in list)
            {
                Logger.Instance.Info($"Import settings, email {email}");
                key = $"{email}.encryp"; // bool but string works too
                _Import(key, regkey, existing.Key2Value, settings.Key2Value);

                key = $"{email}.private";
                _Import(key, regkey, existing.Key2Value, settings.Key2Value);

                key = $"{email}.public";
                _Import(key, regkey, existing.Key2Value, settings.Key2Value);

                key = $"{email}.name";
                _Import(key, regkey, existing.Key2Value, settings.Key2Value);

                key = $"{email}.password";
                _Import(key, regkey, existing.Key2Value, settings.Key2Value);

                key = $"{email}.imap";
                _Import(key, regkey, existing.Key2Value, settings.Key2Value);
            }

            Logger.Instance.Info("Import settings, addresses...");
            var keys = settings.Addresses.Keys;
            var abt = new AddressBookTable();
            foreach (var email in keys)
            {
                var namekey = settings.Addresses[email];
                abt.Update(email, namekey.Split(','));
            }

            key = "apikey.0";
            _Import(key, regkey, existing.Key2Value, settings.Key2Value);
            key = "apikey.1";
            _Import(key, regkey, existing.Key2Value, settings.Key2Value);
            key = "apikey.3";
            _Import(key, regkey, existing.Key2Value, settings.Key2Value);
            key = "apikey.4";
            _Import(key, regkey, existing.Key2Value, settings.Key2Value);
            key = "openrouter.model";
            _Import(key, regkey, existing.Key2Value, settings.Key2Value);
            key = "openrouter.custom_model";
            _Import(key, regkey, existing.Key2Value, settings.Key2Value);

            key = "email.check.minutes";
            _Import(key, regkey, existing.Key2Value, settings.Key2Value);
            key = "compose.default";
            _Import(key, regkey, existing.Key2Value, settings.Key2Value);

            Logger.Instance.Info("Import settings done");
            MessageBox.Show($"{filename} imported successfully", "Good");
        }

        private void _Import(string key, RegistryKey regkey, Dictionary<string, string> existing, Dictionary<string, string> incoming)
        {
            Logger.Instance.Info("import 0");
            if (!incoming.ContainsKey(key))
                return;
            Logger.Instance.Info("import 1");
            if (!existing.ContainsKey(key))
            {
                Logger.Instance.Info($"import {key}");
                regkey.SetValue(key, incoming[key]);
            }
            else
            {
                Logger.Instance.Info($"import else {key}");
                var value = incoming[key];
                if (value == null || string.IsNullOrEmpty(value))
                    return;
                var e = existing[key];
                if (e.Equals(value))
                    return;
                regkey.SetValue(key, value);
            }
        }

        internal static string Merge(string incoming, string existing)
        {
            if (existing == null || existing.ToString().Length < 1)
                return incoming;

            var emails = incoming.Split(',');
            foreach (var email in emails)
            {
                if (existing.IndexOf(email) > -1)
                    continue;
                existing = $"{existing},{email}";
            }
            return existing;
        }

    } // end of class
}


