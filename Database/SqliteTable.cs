
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Data.SQLite;
using System.IO;

namespace HardMail
{
    //	https://www.sqlite.org/inmemorydb.html
    //	https://www.sqlite.org/backup.html
    //	http://sqlite.1065341.n5.nabble.com/Saving-a-memory-based-SQLite-database-to-disk-td44225.html
    internal class SqliteTable
    {
        string dbName_ = "hardmail.s3db";
        string connStr_ = null!;

        protected SQLiteConnection database_ = null!;
        protected SQLiteTransaction transaction_ = null!;

        protected string[] columnNames_ = new string[0];

        static string projectRoot_ = null!;

        internal SqliteTable()
        {
            dbName_ = $"{Reggy.Username()}.hardmail.s3db";
            projectRoot_ = Util.MyFolder();
 
        }

        protected bool CreateTable(string name, string sql)
        {
            // TODO better to use the create if not exists thing
            object o = SelectOne("SELECT name FROM sqlite_master WHERE type='table' AND name='" + name + "';");
            if (o == null)
                return Execute(sql) == 1;   // does not exist, create the table
            return true;
        }

        // ALTER TABLE mytable ADD COLUMN group TEXT;
        internal void EnsureColumnExists(string table, string column, string alter)
        {
            try
            {
                if (database_ == null)
                    _Open();
                string checkColumn = $"PRAGMA table_info({table});";
                using (var command = new SQLiteCommand(checkColumn, database_))
                {
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                            if (reader["name"].ToString() == column)
                            {
                                _Close();
                                return;
                            }
                    }
                }

                using (var command = new SQLiteCommand(alter, database_))
                {
                    command.ExecuteNonQuery();
                    _Close();
                }
            }
            catch (Exception ex)
            {
                Logger.Instance.Error("Failed to update database with new column " + ex.Message);
            }
        }

        protected bool _Open()
        {
            try
            {
                string path_;
                if (File.Exists(dbName_)) // portable
                    path_ = dbName_;
                else
                    path_ = projectRoot_ + @"\" + dbName_;

                connStr_ = @"Data Source=" + path_ + ";trusted_connection=true";

                //				SQLiteDateFormats.ISO8601;
                if (!File.Exists(path_))
                {
                    Logger.Instance.Info("Creating new database " + dbName_);
                    SQLiteConnection.CreateFile(path_);
                }
                database_ = new SQLiteConnection(connStr_);
                database_.Open();

                // required for math functions:
                // 				new SqliteTable().Execute("SELECT load_extension('./libsqlitefunctions.so');");
                return true;
            }
            catch (Exception ex)
            {
                Logger.Instance.Error("Database.Open() " + ex);
                return false;
            }
        }

        public bool IsOpen()
        {
            return database_ != null;
        }

        protected void _Close()
        {
            if (database_ != null)
            {
                database_.Close();
                database_.Dispose();
            }
            database_ = null!;
        }

        protected string getFkingString(Hashtable hash, string name)
        {
            if (hash == null || hash.Count == 0)
                return string.Empty;
            if (hash[name] != null && hash[name]!.GetType() != typeof(System.DBNull))
                return (string)hash[name]!;
            return string.Empty;
        }

        protected List<string> getFkingList(Hashtable hash, string name)
        {
            var list = new List<string>();
            if (hash == null || hash.Count == 0 || hash[name] == null || hash[name]!.GetType() == typeof(DBNull))
                return list;
            string[] strings = hash[name].ToString().Split(",");
            foreach (var item in strings)
                list.Add(item);
            return list;
        }

        void LoadMath_Test()
        {
            Execute("SELECT load_extension('./libsqlitefunctions.so');");
            // List<object[]> x = Select("select cos(radians(45))");
            // System.Diagnostics.Debug.WriteLine(x);
        }

        private bool _BeginTransaction()
        {
            try
            {
                if (database_ == null)
                    _Open();
                transaction_ = database_.BeginTransaction();
                return true;
            }
            catch (Exception ex)
            {
                Logger.Instance.Error("BeginTransaction() " + ex);
                return false;
            }
        }

        private void _CommitTransaction()
        {
            try
            {
                if (transaction_ != null)
                    transaction_.Commit();
            }
            catch (Exception ex)
            {
                Logger.Instance.Error("CommitTransaction() " + ex);
            }
        }

        private SQLiteCommand GetCommand()
        {
            if (database_ == null)
                _Open();
            return new SQLiteCommand(database_);
        }

        private void Insert_with_parameter_example()
        {
            using (SQLiteTransaction mytransaction = database_.BeginTransaction())
            {
                using (SQLiteCommand mycommand = new SQLiteCommand(database_))
                {
                    SQLiteParameter myparam = new SQLiteParameter();
                    int n;

                    mycommand.CommandText = "INSERT INTO MyTable (Id) VALUES(?)";
                    mycommand.Parameters.Add(myparam);

                    for (n = 0; n < 100000; n++)
                    {
                        myparam.Value = n + 1;
                        mycommand.ExecuteNonQuery();
                    }
                }
                mytransaction.Commit();
            }
        }

        internal int Execute(string sql, object[] parms)
        {
            try
            {
                if (database_ == null)
                    _Open();
                SQLiteCommand command = new SQLiteCommand(database_);
                command.CommandText = sql;
                for (int i = 0; i < parms.Length; i++)
                    command.Parameters.Add(new SQLiteParameter("@p" + i) { Value = parms[i], });

                int rowsUpdated = command.ExecuteNonQuery();
                return rowsUpdated;
            }
            catch (SQLiteException sex)
            {
                if (sex.Message.Contains("are not unique") || sex.Message.Contains("must be unique"))
                {
                    // garbage in, ignore
                    return 0;
                }
                Logger.Instance.Error("SQLite exception Update(" + sql + ") " + sex);
                return 0;
            }
            catch (Exception ex)
            {
                Logger.Instance.Error("Database.Update(" + sql + ") " + ex);
                return 0;
            }
            finally
            {
                _Close();
            }
        }

        internal int Execute(string sql, string[] paramNames, object[] parms)
        {
            try
            {
                if (database_ == null)
                    _Open();
                SQLiteCommand command = new SQLiteCommand(database_);
                command.CommandText = sql;
                for (int i = 0; i < paramNames.Length && i < parms.Length; i++)
                    command.Parameters.Add(new SQLiteParameter(paramNames[i], parms[i]));
                int rowsUpdated = command.ExecuteNonQuery();
                return rowsUpdated;
            }
            catch (SQLiteException sex)
            {
                if (sex.Message.Contains("are not unique") || sex.Message.Contains("must be unique"))
                {
                    // garbage in, ignore
                    return 0;
                }
                Logger.Instance.Error("SQLite exception Update(" + sql + ") " + sex);
                return 0;
            }
            catch (Exception ex)
            {
                Logger.Instance.Error("Database.Update(" + sql + ") " + ex);
                return 0;
            }
            finally
            {
                _Close();
            }
        }

        internal int Execute(string sql)
        {
            SQLiteCommand command = null;
            try
            {
                if (database_ == null)
                    _Open();
                command = new SQLiteCommand(database_);
                command.CommandText = sql;
                int rowsUpdated = command.ExecuteNonQuery();
                return rowsUpdated;
            }
            catch (SQLiteException sex)
            {
                if (sex.Message.Contains("are not unique") || sex.Message.Contains("must be unique"))
                {
                    // garbage in, ignore
                    return 0;
                }
                Logger.Instance.Error("SQLite exception Update(" + sql + ") " + sex);
                return 0;
            }
            catch (Exception ex)
            {
                Logger.Instance.Error("Database.Update(" + sql + ") " + ex);
                return 0;
            }
            finally
            {
                if (command != null)
                    command.Dispose();
                _Close();
            }
        }

        internal object SelectOne(string select)
        {
            List<object[]> rows = pSelect(select);
            if (rows.Count == 1 && rows[0].Length == 1)
                return rows[0][0];
            return null!;
        }

        internal List<Hashtable> Select(string sql, object[] parms) // , int columns, object[] parms)
        {
            columnNames_ = null;
            List<object[]> rows = new List<object[]>();
            List<Hashtable> rows2 = new();
            try
            {
                if (database_ == null)
                    _Open();
                if (database_ == null)
                    return rows2;
                SQLiteCommand command = new SQLiteCommand(database_);
                command.CommandText = sql;
                if (parms != null)
                    for (int i = 0; i < parms.Length; i++)
                        command.Parameters.Add(new SQLiteParameter("@p" + i) { Value = parms[i], });
                SQLiteDataReader dr = command.ExecuteReader();
                while (dr.Read())
                {
                    object[] row = new object[dr.FieldCount];
                    if (columnNames_ == null && dr.FieldCount > 0)
                    {
                        columnNames_ = new string[dr.FieldCount];
                        for (int i = 0; i < dr.FieldCount; i++)
                            columnNames_[i] = dr.GetName(i);
                    }
                    Hashtable ht = new Hashtable();
                    for (int i = 0; i < dr.FieldCount; i++)
                    {
                        row[i] = dr.GetValue(i);
                        ht.Add(dr.GetName(i), dr.GetValue(i));
                    }
                    rows2.Add(ht);
                    if (EmptyRow(row))
                        continue;
                    rows.Add(row);
                }
            }
            catch (Exception ex)
            {
                string p = string.Empty;
                if (parms != null)
                    foreach (object s in parms)
                        p += s + ",";
                Logger.Instance.Error("Database.Read(" + sql + "," + p + ") " + ex);
            }
            finally
            {
                _Close();
            }
            return rows2;
        }

        private List<object[]> pSelect(string sql) // , int columns, object[] parms)
        {
            columnNames_ = null;
            List<object[]> rows = new List<object[]>();
            try
            {
                if (database_ == null)
                    _Open();
                if (database_ == null)
                    return rows;
                SQLiteCommand command = new SQLiteCommand(database_);
                command.CommandText = sql;
                SQLiteDataReader dr = command.ExecuteReader();
                while (dr.Read())
                {
                    object[] row = new object[dr.FieldCount];
                    if (columnNames_ == null && dr.FieldCount > 0)
                    {
                        columnNames_ = new string[dr.FieldCount];
                        for (int i = 0; i < dr.FieldCount; i++)
                            columnNames_[i] = dr.GetName(i);
                    }
                    for (int i = 0; i < dr.FieldCount; i++)
                    {
                        row[i] = dr.GetValue(i);
                    }
                    if (EmptyRow(row))
                        continue;
                    rows.Add(row);
                }
            }
            catch (Exception ex)
            {
                Logger.Instance.Error("Database.Read() " + ex);
            }
            _Close();
            return rows;
        }

        private bool EmptyRow(object[] row)
        {
            if (row == null || row.Length == 0)
                return true;
            object n = row[0];
            if (n.GetType().ToString().Equals("System.DBNull"))
                return true;
            return false;
        }
    }
}
