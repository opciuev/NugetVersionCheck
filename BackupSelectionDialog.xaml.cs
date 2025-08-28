using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace NugetVersionCheck
{
    public partial class BackupSelectionDialog : Window
    {
        public string SelectedBackup { get; private set; } = string.Empty;

        public BackupSelectionDialog(List<string> backupFiles)
        {
            InitializeComponent();
            BackupListBox.ItemsSource = backupFiles;
            BackupListBox.SelectionChanged += BackupListBox_SelectionChanged;
        }

        private void BackupListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            DeleteButton.IsEnabled = BackupListBox.SelectedItem != null;
        }

        private void DeleteButton_Click(object sender, RoutedEventArgs e)
        {
            if (BackupListBox.SelectedItem is string selectedBackup)
            {
                SelectedBackup = selectedBackup;
                DialogResult = true;
                Close();
            }
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }

    public class BackupInfoConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is string fileName)
            {
                try
                {
                    var backupDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "NugetBackups");
                    var fullPath = Path.Combine(backupDir, fileName);
                    
                    if (File.Exists(fullPath))
                    {
                        var fileInfo = new FileInfo(fullPath);
                        var size = fileInfo.Length < 1024 ? $"{fileInfo.Length} bytes" :
                                  fileInfo.Length < 1024 * 1024 ? $"{fileInfo.Length / 1024:F1} KB" :
                                  $"{fileInfo.Length / (1024 * 1024):F1} MB";
                        
                        return $"Created: {fileInfo.CreationTime:yyyy-MM-dd HH:mm:ss} | Size: {size}";
                    }
                }
                catch
                {
                    // 忽略错误
                }
            }
            return "File information not available";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
