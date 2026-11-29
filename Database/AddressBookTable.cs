using System;
using System.Collections;
using System.Collections.Generic;

namespace HardMail
{
    class AddressBookTable : SqliteTable
    {
        string ADDRESSBOOK = "CREATE TABLE [AddressBook] (" +
                        "	[name] VARCHAR NOT NULL," +
                        "	[email] VARCHAR NOT NULL," +
                        "	[key] VARCHAR NULL," +
                        "	[created] INTEGER NOT NULL," +
                        "	PRIMARY KEY ([name],[email],[created]))";

        public AddressBookTable() : base()
        {
            CreateTable("AddressBook", ADDRESSBOOK);
        }

        public bool Insert(string name, string email, string key, DateTime when)
        {
            string sql = "Insert Into AddressBook values (@p0, @p1, @p2, @p3)";
            long time_t = Util.date2Unix(when);
            return Execute(sql, [name, email, key, time_t]) == 1;
        }

        internal object GetId(string email)
        {
            string sql = "Select rowid From AddressBook Where LOWER(email) = '" + email.ToLower() + "'";
            return SelectOne(sql);
        }

        internal object GetEmail(string name)
        {
            if (name == null || name.Trim().Length == 0)
                return null;
            string sql = "Select LOWER(email) From AddressBook Where LOWER(name) = '" + name.ToLower() + "'";
            return SelectOne(sql);
        }

        internal bool Update(int id, string name, string email)
        {
            string sql = "Update AddressBook Set name = @p0, email = @p1 Where rowid = " + id + " and (name != @p0 or email != @p1)";
            return Execute(sql, [name, email]) == 1;
        }

        internal void Update(string email, string[] namekey)
        {
            if (namekey.Length != 2)
                return;
            object id = GetId(email);
            if (id != null)
            {
                int ii = int.Parse(id.ToString());
                Update(ii, namekey[0], email);
            }
            else
                Insert(namekey[0], email, namekey[1], DateTime.Now);
        }

        internal List<Hashtable> GetAll()
        {
            string sql = "Select rowid,name,email,key,created From AddressBook order by LOWER(name)";
            return base.Select(sql, []);
        }

        internal void Delete(string email)
        {
            if (email == null || email.Length < 1)
                return;
            string sql = "Delete From AddressBook Where email = '" + email + "'";
            base.Execute(sql);
        }
    }
}