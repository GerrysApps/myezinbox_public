using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace HardMail
{
    public partial class AddressBookControl : UserControl
    {
        internal static string _copyright = "Copyright (c) 2023 - 2025 GerrysApps.com all rights reserved";

        internal Window parent_ { get; set; }

        internal static AddressBookControl Instance; // be careful can be null

        // must be public
        public class Contact // : ObservableCollection<Contact>
        {
            // must be public
            public Contact() { }

            internal Contact(Hashtable row)
            {
                Int64 i64 = (Int64)row["rowid"];
                id = (int)i64;
                name = row["name"] as string;
                email = row["email"] as string;
                // i64 = (Int64)row["created"];
                // created = (int)i64;
                key = row["email"] == null ? "" : row["key"] as string;
            }

            // only PUBLIC values visible to grid
            public int id = -1;

            // internal int created = -1;
            public string name { set; get; }
            public string email { set; get; }
            public string key { set; get; }
        }

        public AddressBookControl()
        {
            Instance = this;
            InitializeComponent();

            FillGrid(true);
            InitFonts();
        }

        private void FillGrid(bool create)
        {
            ObservableCollection<Contact> contacts = new ObservableCollection<Contact>();

            addressGrid.ItemsSource = contacts;
            if (create)
            {
                addressGrid.ColumnWidth = DataGridLength.SizeToCells;
                addressGrid.Columns.Add(new DataGridTextColumn { Header = "Name", Binding = new Binding("name"), MinWidth = 142 });
                addressGrid.Columns.Add(new DataGridTextColumn { Header = "Email", Binding = new Binding("email"), MinWidth = 142 });
                addressGrid.Columns.Add(new DataGridTextColumn
                {
                    Header = "Public AES-GCM Key",
                    Binding = new Binding("key"),
                    MinWidth = 142,
                    IsReadOnly = true,
                    Width = new DataGridLength(1, DataGridLengthUnitType.Star) // Star means this field takes up the space
                });
            }

            AddressBookTable abt = new AddressBookTable();
            List<Hashtable> rows = abt.GetAll();

            foreach (Hashtable row in rows)
                contacts.Add(new Contact(row));

            // this is cool, save this
            /*
            contacts.Add(new Contact()
            {
                name = "",
                email = "",
                key = ""
            });
			 */

            contacts.CollectionChanged += new System.Collections.Specialized.NotifyCollectionChangedEventHandler(TableChanged);
        }

        protected void ABLostFocus(object sender, RoutedEventArgs e)
        {
            _save();
        }

        // ffff this is called a lot!
        protected void addressGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
        {
        }

        protected void addressGrid_LostFocus(object sender, RoutedEventArgs e)
        {
        }

        internal void _save()
        {
            // move to insure the user is not still editing
            addressGrid.ItemsSource.GetEnumerator().MoveNext();

            AddressBookTable abt = new AddressBookTable();
            System.Collections.IEnumerator ie = addressGrid.ItemsSource.GetEnumerator();
            while (ie.MoveNext())
            {
                try
                {
                    Contact c = (Contact)ie.Current;
                    if (c.id < 0 && !string.IsNullOrEmpty(c.name) && !string.IsNullOrEmpty((c.email)))
                    {
                        if (abt.Insert(c.name, c.email, "", DateTime.UtcNow))
                            c.id = Util.GetInt(abt.GetId(c.email));
                    }
                    else if (!string.IsNullOrEmpty(c.name) && !string.IsNullOrEmpty((c.email)))
                        abt.Update(c.id, c.name, c.email); // do not update the key
                }
                catch (Exception ex)
                {
                    Logger.Instance.Error("Save address book entry: " + ex.Message);
                }
            }
        }

        //			parent_.Close();

        //			if (hide)
        //	            mycontainer.CloseAddressbook();

        protected void TableChanged(object sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
        {
            AddressBookTable abt = new AddressBookTable();
            if (e.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Remove)
            {
                foreach (object item in e.OldItems)
                {
                    Debug.WriteLine("hey soemthing was removed " + item);
                    abt.Delete(((Contact)item).email);
                }
            }
        }

        internal void Refresh()
        {
            FillGrid(false);
        }

        private void InitFonts()
        {
            var fontsize = Reggy.GetDoubleValue("fontsize");
            if (fontsize == 0 || fontsize < 8 || fontsize > 22)
                return;

            int defaul = 12;
            var larger = fontsize > defaul;

            if (larger)
                this.FontSize = fontsize;
            if (!larger)
                this.FontSize = fontsize;
        }
    }

}
