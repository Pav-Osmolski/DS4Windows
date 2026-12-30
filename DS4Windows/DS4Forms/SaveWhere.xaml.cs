/*
DS4Windows
Copyright (C) 2023  Travis Nickles

This program is free software: you can redistribute it and/or modify
it under the terms of the GNU General Public License as published by
the Free Software Foundation, either version 3 of the License, or
(at your option) any later version.

This program is distributed in the hope that it will be useful,
but WITHOUT ANY WARRANTY; without even the implied warranty of
MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
GNU General Public License for more details.

You should have received a copy of the GNU General Public License
along with this program.  If not, see <https://www.gnu.org/licenses/>.
*/

using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using DS4Windows;
using DS4WinWPF.Translations;


namespace DS4WinWPF.DS4Forms
{
    /// <summary>
    /// Interaction logic for SaveWhere.xaml
    /// </summary>
    public partial class SaveWhere : Window
    {
        private readonly SettingsStorage storage;
        public bool ChoiceMade { get; private set; }

        private sealed record Location(string Name, string Description, string FolderPath,
            string Icon, Visibility Recommendation)
        {
            public string Help => $"{Description} {FolderPath}";
        }

        private static string Text(string name) => Strings.ResourceManager.GetString("SaveWhere." + name);

        public SaveWhere(bool multisavespots) : this(multisavespots, SettingsStorage.Current) { }

        internal SaveWhere(bool multisavespots, SettingsStorage storage)
        {
            if (PortableLabContext.IsActive)
                throw new InvalidOperationException(UiText.Get("Portable lab configuration location is fixed."));
            this.storage = storage;
            InitializeComponent();
            Title = "DS4Windows · " + UiText.Get("Save location");
            MaxWidth = SystemParameters.WorkArea.Width;
            MaxHeight = SystemParameters.WorkArea.Height;
            existingHelp.Visibility = multisavespots ? Visibility.Visible : Visibility.Collapsed;
            Configure(appdataBtn, SettingsFolder.AppData, "AppData", Text("AccountHelp"),
                "M16 7 A4 4 0 1 1 8 7 A4 4 0 1 1 16 7 M4 21 V19 C4 12 20 12 20 19 V21 Z",
                recommended: !multisavespots);
            Configure(progFolderBtn, SettingsFolder.Program, Text("ProgramFolder"), Text("PortableHelp"),
                "M2 7 V5 Q2 4 3 4 H9 L12 7 H21 Q22 7 22 8 V19 Q22 20 21 20 H3 Q2 20 2 19 Z M2 10 H22");
        }

        private void Configure(Button button, SettingsFolder folder, string name, string description,
            string icon, bool recommended = false)
        {
            string root = storage.Root(folder);
            button.IsEnabled = SettingsStorage.CanWrite(root, out _);
            button.Content = new Location(name, button.IsEnabled ? description : Text("NotWritable"), root, icon,
                recommended && button.IsEnabled ? Visibility.Visible : Visibility.Collapsed);
        }

        private void ProgFolderBtn_Click(object sender, RoutedEventArgs e) => Choose(SettingsFolder.Program);

        private void AppdataBtn_Click(object sender, RoutedEventArgs e) => Choose(SettingsFolder.AppData);

        private void Choose(SettingsFolder folder)
        {
            try
            {
                bool firstRun = storage.SelectForStartup(folder);
                Global.SaveWhere(storage.Root(folder));
                Global.firstRun = firstRun;
                ChoiceMade = true;
                Close();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or System.Xml.XmlException)
            {
                MessageBox.Show(this, error.Message, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }
}
