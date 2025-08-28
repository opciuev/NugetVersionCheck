using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using WpfMessageBox = System.Windows.MessageBox;
using NugetVersionCheck.Models;

namespace NugetVersionCheck
{
    public partial class BackupManagerWindow : Window
    {
        private readonly ObservableCollection<BackupFileInfo> _backupFiles;
        private readonly string _rootDirectory;

        public BackupManagerWindow(string rootDirectory)
        {
            InitializeComponent();
            _rootDirectory = rootDirectory;
            _backupFiles = new ObservableCollection<BackupFileInfo>();
            BackupListView.ItemsSource = _backupFiles;
            
            LoadBackupFiles();
        }

        private void LoadBackupFiles()
        {
            _backupFiles.Clear();
            
            if (string.IsNullOrEmpty(_rootDirectory) || !Directory.Exists(_rootDirectory))
                return;

            try
            {
                var backupFiles = Directory.GetFiles(_rootDirectory, "*.backup_*", SearchOption.AllDirectories);
                
                foreach (var backupFile in backupFiles.OrderByDescending(f => File.GetCreationTime(f)))
                {
                    var fileInfo = new FileInfo(backupFile);
                    var originalFile = backupFile.Substring(0, backupFile.LastIndexOf(".backup_"));
                    
                    _backupFiles.Add(new BackupFileInfo
                    {
                        BackupPath = backupFile,
                        ProjectFileName = Path.GetFileName(originalFile),
                        BackupDate = fileInfo.CreationTime.ToString("yyyy-MM-dd HH:mm:ss"),
                        FileSize = FormatFileSize(fileInfo.Length),
                        IsSelected = false
                    });
                }

                UpdateStatistics();
            }
            catch (Exception ex)
            {
                WpfMessageBox.Show($"Error loading backup files: {ex.Message}", "Error", 
                                 MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private string FormatFileSize(long bytes)
        {
            if (bytes < 1024) return $"{bytes} B";
            if (bytes < 1024 * 1024) return $"{bytes / 1024:F1} KB";
            return $"{bytes / (1024 * 1024):F1} MB";
        }

        private void UpdateStatistics()
        {
            var totalCount = _backupFiles.Count;
            var selectedCount = _backupFiles.Count(b => b.IsSelected);
            var totalSize = _backupFiles.Sum(b => new FileInfo(b.BackupPath).Length);

            BackupStatsText.Text = $"Total: {totalCount} backup files ({FormatFileSize(totalSize)})";
            SelectedBackupCountText.Text = selectedCount > 0 ? $"Selected: {selectedCount}" : "";
            
            RestoreSelectedButton.IsEnabled = selectedCount > 0;
            DeleteSelectedButton.IsEnabled = selectedCount > 0;
        }

        private void SelectAllBackupsCheckBox_Checked(object sender, RoutedEventArgs e)
        {
            foreach (var backup in _backupFiles)
            {
                backup.IsSelected = true;
            }
            UpdateStatistics();
        }

        private void SelectAllBackupsCheckBox_Unchecked(object sender, RoutedEventArgs e)
        {
            foreach (var backup in _backupFiles)
            {
                backup.IsSelected = false;
            }
            UpdateStatistics();
        }

        private void BackupCheckBox_Checked(object sender, RoutedEventArgs e)
        {
            UpdateStatistics();
        }

        private void BackupCheckBox_Unchecked(object sender, RoutedEventArgs e)
        {
            UpdateStatistics();
        }

        private void RefreshButton_Click(object sender, RoutedEventArgs e)
        {
            LoadBackupFiles();
        }

        private void RestoreSelectedButton_Click(object sender, RoutedEventArgs e)
        {
            var selectedBackups = _backupFiles.Where(b => b.IsSelected).ToList();
            
            if (!selectedBackups.Any())
                return;

            var result = WpfMessageBox.Show(
                $"Are you sure you want to restore {selectedBackups.Count} backup file(s)?\n\n" +
                "This will overwrite the current project files with the backup versions.",
                "Confirm Restore", MessageBoxButton.YesNo, MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                int successCount = 0;
                int failCount = 0;
                var errors = new List<string>();

                foreach (var backup in selectedBackups)
                {
                    try
                    {
                        var originalFile = backup.BackupPath.Substring(0, backup.BackupPath.LastIndexOf(".backup_"));
                        File.Copy(backup.BackupPath, originalFile, true);
                        successCount++;
                    }
                    catch (Exception ex)
                    {
                        failCount++;
                        errors.Add($"{backup.ProjectFileName}: {ex.Message}");
                    }
                }

                var message = $"Restore completed.\n\nSuccessful: {successCount}\nFailed: {failCount}";
                if (errors.Any())
                {
                    message += $"\n\nErrors:\n{string.Join("\n", errors)}";
                }

                WpfMessageBox.Show(message, "Restore Results", 
                                 MessageBoxButton.OK, 
                                 failCount > 0 ? MessageBoxImage.Warning : MessageBoxImage.Information);
            }
        }

        private void DeleteSelectedButton_Click(object sender, RoutedEventArgs e)
        {
            var selectedBackups = _backupFiles.Where(b => b.IsSelected).ToList();
            
            if (!selectedBackups.Any())
                return;

            var result = WpfMessageBox.Show(
                $"Are you sure you want to delete {selectedBackups.Count} backup file(s)?\n\n" +
                "This action cannot be undone.",
                "Confirm Delete", MessageBoxButton.YesNo, MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                int successCount = 0;
                int failCount = 0;
                var errors = new List<string>();

                foreach (var backup in selectedBackups)
                {
                    try
                    {
                        File.Delete(backup.BackupPath);
                        successCount++;
                    }
                    catch (Exception ex)
                    {
                        failCount++;
                        errors.Add($"{backup.ProjectFileName}: {ex.Message}");
                    }
                }

                var message = $"Delete completed.\n\nDeleted: {successCount}\nFailed: {failCount}";
                if (errors.Any())
                {
                    message += $"\n\nErrors:\n{string.Join("\n", errors)}";
                }

                WpfMessageBox.Show(message, "Delete Results", 
                                 MessageBoxButton.OK, 
                                 failCount > 0 ? MessageBoxImage.Warning : MessageBoxImage.Information);

                LoadBackupFiles(); // Refresh the list
            }
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
