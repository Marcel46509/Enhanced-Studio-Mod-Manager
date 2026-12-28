using System.Windows;
using System.Windows.Controls;
using System.Text.RegularExpressions;

namespace RobloxStudioModManager.WPF
{
    public partial class FlagCreator : Window
    {
        public CustomFlag Result { get; private set; }
        private static readonly string[] classes = { "F", "DF", "SF" };

        public FlagCreator() => InitializeComponent();

        private void Button_Click(object sender, RoutedEventArgs e) => Close();

        private void Button_Click_1(object sender, RoutedEventArgs e)
        {
            string classType = classes[flagClass.SelectedIndex];
            string type = classType + ((ComboBoxItem)flagType.SelectedItem).Content;
            string name = Regex.Replace(flagName.Text, "[^A-Za-z0-9_]", "");

            if (flagName.Text != name)
                flagName.Text = name;

            if (string.IsNullOrEmpty(name))
            {
                MessageBox.Show
                (
                    $"Please enter a name for the {type}!",
                    "Invalid submission!",

                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );

                return;
            }

            Result = new CustomFlag(type, name);
            DialogResult = true;
        }
    }
}
