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
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace DS4WinWPF.DS4Forms
{
    /// <summary>
    /// Interaction logic for ColorPickerWindow.xaml
    /// </summary>
    public partial class ColorPickerWindow : Window
    {
        public delegate void ColorChangedHandler(ColorPickerWindow sender, Color color);
        public event ColorChangedHandler ColorChanged;

        public ColorPickerWindow()
        {
            InitializeComponent();
            Title = global::DS4Windows.UiText.Get("Choose colour");
            hint.Text = global::DS4Windows.UiText.Get("Changes are previewed immediately.");
            closeButton.Content = global::DS4Windows.UiText.Get("Close");
        }

        internal ColorPickerWindow(Color initialColor) : this()
        {
            colorPicker.SelectedColor = initialColor;
            hint.Text = global::DS4Windows.UiText.Get("Select Apply to use this colour.");
            closeButton.Visibility = Visibility.Collapsed;
            cancelButton.Content = global::DS4Windows.UiText.Get("Cancel");
            cancelButton.IsCancel = true;
            cancelButton.Visibility = Visibility.Visible;
            applyButton.Content = global::DS4Windows.UiText.Get("Apply");
            applyButton.IsDefault = true;
            applyButton.Visibility = Visibility.Visible;
        }

        private void Apply_Click(object sender, RoutedEventArgs e) => DialogResult = true;

        private void Close_Click(object sender, RoutedEventArgs e) => Close();

        private void ColorPicker_SelectedColorChanged(object sender, RoutedPropertyChangedEventArgs<Color?> e)
        {
            ColorChanged?.Invoke(this, e.NewValue.GetValueOrDefault());
        }
    }
}
