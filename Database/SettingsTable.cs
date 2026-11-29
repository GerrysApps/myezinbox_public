using System.Collections;
using System.Collections.Generic;

namespace HardMail
{
    class Setting
    {
        internal string name = string.Empty;
        internal string value = string.Empty;
    }



    class SettingsTable : SqliteTable
    {
        string CREATE = "CREATE TABLE If Not Exists [Settings] (" +
                        " [name] VARCHAR NOT NULL," +
                        " [value] VARCHAR NOT NULL" +
                        ")";

        internal SettingsTable() : base()
        {
            base.CreateTable("Settings", CREATE);
        }

        // june 23, remove this method say at the end of Aug
        /*
        internal void MigrateToReg()
        {
            // don't call this method if Reggy.GetEmails() returns a value

            string sql = "Select rowid,* From Settings where name like 'email.%@%' order by name";
            List<Hashtable> emails = base.Select(sql, new object[] { });

            if (emails.Count == 0)
                return;

            string emailsList = string.Empty;
            foreach (Hashtable hash in emails)
            {
                var kitty = new Kitty();
                kitty.email = hash[" name"]?.ToString()!.Substring(6);
                object o = Get(" name", kitty.email);
                if (o != null)
                    kitty.name = o.ToString();

                kitty.password = PassMan.Get(kitty.email);

                {
                    if (emailsList.Length > 0)
                        emailsList += ",";
                    emailsList += kitty.email.Trim().ToLower();
                }
            }

            if (!string.IsNullOrEmpty(emailsList))
                Reggy.SaveEmails(emailsList);

            sql = $"Delete From Settings where name like 'email.%'";
            Execute(sql);
        }
        */

        // keep for now
        /*
        object Get(string field, string address)
        {
            var fieldvalue = Reggy.GetStringValue($"{field}.{address}");
            if (fieldvalue != null)
                return fieldvalue;

            // database second
            string key = $"{field}.{address}";
            return base.SelectOne($"Select value From Settings Where name = '{key}'");
        }
        */
    }
}