using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using WinForms = System.Windows.Forms;
using WpfMessageBox = System.Windows.MessageBox;
using WpfSaveFileDialog = Microsoft.Win32.SaveFileDialog;
using NugetVersionCheck.Models;
using NugetVersionCheck.Services;

namespace NugetVersionCheck
{
    public partial class MainWindow : Window
    {
        private readonly PackageChecker _packageChecker;
        private readonly ObservableCollection<PackageInfo> _packageResults;

        public MainWindow()
        {
            InitializeComponent();
            _packageChecker = new PackageChecker();
            _packageResults = new ObservableCollection<PackageInfo>();
            ResultsListView.ItemsSource = _packageResults;
        }

        private void BrowseButton_Click(object sender, RoutedEventArgs e)
        {
            using var dialog = new WinForms.FolderBrowserDialog
            {
                Description = "Select Project Directory",
                UseDescriptionForTitle = true,
                ShowNewFolderButton = false
            };

            if (dialog.ShowDialog() == WinForms.DialogResult.OK)
            {
                DirectoryTextBox.Text = dialog.SelectedPath;
                CheckButton.IsEnabled = !string.IsNullOrEmpty(dialog.SelectedPath);
                ExportButton.IsEnabled = false;
                _packageResults.Clear();
                UpdateStatusText("Directory selected. Click 'Check Packages' to scan for NuGet packages.");
            }
        }

        private async void CheckButton_Click(object sender, RoutedEventArgs e)
        {
            var directory = DirectoryTextBox.Text;
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
            {
                WpfMessageBox.Show("Please select a valid directory.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            try
            {
                SetUIState(false);
                _packageResults.Clear();
                ProgressBar.Visibility = Visibility.Visible;
                ProgressBar.IsIndeterminate = true;
                UpdateStatusText("Scanning for .csproj files...");

                var progress = new Progress<string>(message => UpdateStatusText(message));
                var results = await _packageChecker.CheckPackagesAsync(directory, progress);

                ProgressBar.Visibility = Visibility.Collapsed;
                
                foreach (var result in results)
                {
                    _packageResults.Add(result);
                }

                var outdatedCount = results.Count(r => r.Status == "Outdated");
                var upToDateCount = results.Count(r => r.Status == "Up to date");
                var errorCount = results.Count(r => r.Status == "Error");
                var prereleaseToStableCount = results.Count(r => r.Status == "Prerelease → Stable");
                var prereleaseCount = results.Count(r => r.Status == "Prerelease");

                UpdateStatusText($"Scan completed. Found {results.Count} packages.");
                CountText.Text = $"Outdated: {outdatedCount} | Up to date: {upToDateCount} | Prerelease→Stable: {prereleaseToStableCount} | Prerelease: {prereleaseCount} | Errors: {errorCount}";
                
                ExportButton.IsEnabled = results.Any();
                DeleteBackupButton.IsEnabled = results.Any();
            }
            catch (Exception ex)
            {
                WpfMessageBox.Show($"An error occurred: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                UpdateStatusText("Error occurred during scan.");
            }
            finally
            {
                SetUIState(true);
                ProgressBar.Visibility = Visibility.Collapsed;
            }
        }

        private void ExportButton_Click(object sender, RoutedEventArgs e)
        {
            if (!_packageResults.Any())
            {
                WpfMessageBox.Show("No data to export.", "Information", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var saveDialog = new WpfSaveFileDialog
            {
                Filter = "HTML files (*.html)|*.html|JSON files (*.json)|*.json",
                DefaultExt = "html",
                FileName = $"NuGet_Report_{DateTime.Now:yyyyMMdd_HHmmss}"
            };

            if (saveDialog.ShowDialog() == true)
            {
                try
                {
                    var reportGenerator = new ReportGenerator();
                    var extension = Path.GetExtension(saveDialog.FileName).ToLower();
                    
                    if (extension == ".html")
                    {
                        reportGenerator.GenerateHtmlReport(_packageResults.ToList(), saveDialog.FileName);
                    }
                    else if (extension == ".json")
                    {
                        reportGenerator.GenerateJsonReport(_packageResults.ToList(), saveDialog.FileName);
                    }

                    WpfMessageBox.Show($"Report exported successfully to:\n{saveDialog.FileName}",
                                  "Export Complete", MessageBoxButton.OK, MessageBoxImage.Information);
                    UpdateStatusText($"Report exported to {Path.GetFileName(saveDialog.FileName)}");
                }
                catch (Exception ex)
                {
                    WpfMessageBox.Show($"Failed to export report: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void SetUIState(bool enabled)
        {
            BrowseButton.IsEnabled = enabled;
            CheckButton.IsEnabled = enabled && !string.IsNullOrEmpty(DirectoryTextBox.Text) && Directory.Exists(DirectoryTextBox.Text);
            ExportButton.IsEnabled = enabled && _packageResults.Any();
            UpdateSelectedButton.IsEnabled = enabled && _packageResults.Any(p => p.IsSelected);
            SelectAllCheckBox.IsEnabled = enabled && _packageResults.Any();
            CreateBackupCheckBox.IsEnabled = enabled;
            DeleteBackupButton.IsEnabled = enabled && !string.IsNullOrEmpty(DirectoryTextBox.Text) && Directory.Exists(DirectoryTextBox.Text);
            DirectoryTextBox.IsEnabled = enabled;
        }

        private void DeleteBackupButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // 获取备份目录
                var backupDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "NugetBackups");

                if (!Directory.Exists(backupDir))
                {
                    WpfMessageBox.Show("No backup directory found.", "Info",
                                     MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                // 获取所有备份文件
                var backupFiles = Directory.GetFiles(backupDir, "*.backup")
                                          .Select(f => Path.GetFileName(f))
                                          .OrderByDescending(f => f)
                                          .ToList();

                if (!backupFiles.Any())
                {
                    WpfMessageBox.Show("No backup files found.", "Info",
                                     MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                // 创建选择对话框
                var dialog = new BackupSelectionDialog(backupFiles);
                if (dialog.ShowDialog() == true && !string.IsNullOrEmpty(dialog.SelectedBackup))
                {
                    var backupPath = Path.Combine(backupDir, dialog.SelectedBackup);
                    var result = WpfMessageBox.Show(
                        $"Are you sure you want to delete this backup?\n\n{dialog.SelectedBackup}\n\nThis action cannot be undone.",
                        "Confirm Delete",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Warning);

                    if (result == MessageBoxResult.Yes)
                    {
                        File.Delete(backupPath);
                        WpfMessageBox.Show($"Backup deleted successfully:\n{dialog.SelectedBackup}", "Success",
                                         MessageBoxButton.OK, MessageBoxImage.Information);
                        UpdateStatusText($"Deleted backup: {dialog.SelectedBackup}");
                    }
                }
            }
            catch (Exception ex)
            {
                WpfMessageBox.Show($"Error deleting backup: {ex.Message}", "Error",
                                 MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void UpdateStatusText(string text)
        {
            StatusText.Text = text;
        }

        private void DirectoryTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            var directory = DirectoryTextBox.Text;
            var isValidDirectory = !string.IsNullOrWhiteSpace(directory) && Directory.Exists(directory);
            CheckButton.IsEnabled = isValidDirectory;

            if (isValidDirectory)
            {
                UpdateStatusText("Valid directory path. Click 'Check Packages' to scan for NuGet packages.");
            }
            else if (!string.IsNullOrWhiteSpace(directory))
            {
                UpdateStatusText("Invalid directory path.");
            }
            else
            {
                UpdateStatusText("Ready");
            }
        }

        private void SelectAllCheckBox_Checked(object sender, RoutedEventArgs e)
        {
            foreach (var package in _packageResults)
            {
                package.IsSelected = true;
            }
            UpdateSelectedCount();
            UpdateSelectedButton.IsEnabled = true;
        }

        private void SelectAllCheckBox_Unchecked(object sender, RoutedEventArgs e)
        {
            foreach (var package in _packageResults)
            {
                package.IsSelected = false;
            }
            UpdateSelectedCount();
            UpdateSelectedButton.IsEnabled = false;
        }

        private void HeaderCheckBox_Checked(object sender, RoutedEventArgs e)
        {
            SelectAllCheckBox.IsChecked = true;
        }

        private void HeaderCheckBox_Unchecked(object sender, RoutedEventArgs e)
        {
            SelectAllCheckBox.IsChecked = false;
        }

        private void ItemCheckBox_Checked(object sender, RoutedEventArgs e)
        {
            UpdateSelectedCount();
            UpdateSelectedButton.IsEnabled = _packageResults.Any(p => p.IsSelected);
        }

        private void ItemCheckBox_Unchecked(object sender, RoutedEventArgs e)
        {
            UpdateSelectedCount();
            UpdateSelectedButton.IsEnabled = _packageResults.Any(p => p.IsSelected);
        }

        private void UpdateSelectedCount()
        {
            var selectedCount = _packageResults.Count(p => p.IsSelected);
            var updatableSelectedCount = _packageResults.Count(p => p.IsSelected &&
                (p.Status == "Outdated" || p.Status == "Prerelease → Stable"));

            SelectedCountText.Text = selectedCount > 0
                ? $"Selected: {selectedCount} ({updatableSelectedCount} updatable)"
                : "";
        }

        private async void UpdateSelectedButton_Click(object sender, RoutedEventArgs e)
        {
            var selectedPackages = _packageResults.Where(p => p.IsSelected &&
                (p.Status == "Outdated" || p.Status == "Prerelease → Stable")).ToList();

            if (!selectedPackages.Any())
            {
                WpfMessageBox.Show("No updatable packages selected for update.", "Information",
                                 MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var result = WpfMessageBox.Show(
                $"Are you sure you want to update {selectedPackages.Count} package(s)?\n\n" +
                "This will modify your project files (.csproj) to use the latest versions.",
                "Confirm Update", MessageBoxButton.YesNo, MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                try
                {
                    SetUIState(false);
                    ProgressBar.Visibility = Visibility.Visible;
                    ProgressBar.IsIndeterminate = true;
                    UpdateStatusText("Updating selected packages...");

                    var updater = new PackageUpdater();
                    var progress = new Progress<string>(message => UpdateStatusText(message));
                    var createBackup = CreateBackupCheckBox.IsChecked ?? true;

                    var updateResults = await updater.UpdatePackagesAsync(selectedPackages, DirectoryTextBox.Text, createBackup, progress);

                    // Refresh the package information after update
                    var directory = DirectoryTextBox.Text;
                    var refreshedResults = await _packageChecker.CheckPackagesAsync(directory, progress);

                    _packageResults.Clear();
                    foreach (var refreshedResult in refreshedResults)
                    {
                        _packageResults.Add(refreshedResult);
                    }

                    var successCount = updateResults.Count(r => r.Success);
                    var failCount = updateResults.Count(r => !r.Success);

                    UpdateStatusText($"Update completed. {successCount} successful, {failCount} failed.");

                    if (failCount > 0)
                    {
                        var failedPackages = string.Join("\n", updateResults
                            .Where(r => !r.Success)
                            .Select(r => $"- {r.PackageName}: {r.ErrorMessage}"));

                        WpfMessageBox.Show($"Some packages failed to update:\n\n{failedPackages}",
                                         "Update Results", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                    else
                    {
                        WpfMessageBox.Show($"All {successCount} package(s) updated successfully!",
                                         "Update Complete", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
                catch (Exception ex)
                {
                    WpfMessageBox.Show($"An error occurred during update: {ex.Message}",
                                     "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    UpdateStatusText("Update failed.");
                }
                finally
                {
                    SetUIState(true);
                    ProgressBar.Visibility = Visibility.Collapsed;
                    UpdateSelectedCount();
                }
            }
        }

        private void LinkButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is System.Windows.Controls.Button button && button.Tag is string packageName)
            {
                try
                {
                    // 直接打开NuGet包页面
                    var nugetUrl = $"https://www.nuget.org/packages/{packageName}";
                    var psi = new ProcessStartInfo
                    {
                        FileName = nugetUrl,
                        UseShellExecute = true
                    };
                    Process.Start(psi);

                    UpdateStatusText($"Opened NuGet page for {packageName}");
                }
                catch (Exception ex)
                {
                    WpfMessageBox.Show($"Failed to open NuGet page: {ex.Message}", "Error",
                                     MessageBoxButton.OK, MessageBoxImage.Error);
                    UpdateStatusText($"Failed to open NuGet page for {packageName}");
                }
            }
        }
    }
}
