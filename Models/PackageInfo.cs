using System.ComponentModel;

namespace NugetVersionCheck.Models
{
    public class PackageInfo : INotifyPropertyChanged
    {
        private string _projectName = string.Empty;
        private string _packageName = string.Empty;
        private string _currentVersion = string.Empty;
        private string _latestVersion = string.Empty;
        private string _status = string.Empty;
        private DateTime? _releaseDate;
        private string _description = string.Empty;
        private bool _isSelected = false;
        private string _projectPath = string.Empty;
        private string _projectUrl = string.Empty;

        public string ProjectName
        {
            get => _projectName;
            set
            {
                _projectName = value;
                OnPropertyChanged(nameof(ProjectName));
            }
        }

        public string PackageName
        {
            get => _packageName;
            set
            {
                _packageName = value;
                OnPropertyChanged(nameof(PackageName));
            }
        }

        public string CurrentVersion
        {
            get => _currentVersion;
            set
            {
                _currentVersion = value;
                OnPropertyChanged(nameof(CurrentVersion));
            }
        }

        public string LatestVersion
        {
            get => _latestVersion;
            set
            {
                _latestVersion = value;
                OnPropertyChanged(nameof(LatestVersion));
                UpdateStatus();
            }
        }

        public string Status
        {
            get => _status;
            set
            {
                _status = value;
                OnPropertyChanged(nameof(Status));
            }
        }

        public DateTime? ReleaseDate
        {
            get => _releaseDate;
            set
            {
                _releaseDate = value;
                OnPropertyChanged(nameof(ReleaseDate));
                OnPropertyChanged(nameof(ReleaseDateFormatted));
            }
        }

        public string ReleaseDateFormatted
        {
            get
            {
                if (_releaseDate.HasValue && _releaseDate.Value != DateTime.MinValue)
                {
                    // Convert to local time and format as date only
                    var localTime = _releaseDate.Value.ToLocalTime();
                    return localTime.ToString("yyyy-MM-dd");
                }
                return "Unknown";
            }
        }

        public string Description
        {
            get => _description;
            set
            {
                _description = value;
                OnPropertyChanged(nameof(Description));
            }
        }

        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                _isSelected = value;
                OnPropertyChanged(nameof(IsSelected));
            }
        }

        public string ProjectPath
        {
            get => _projectPath;
            set
            {
                _projectPath = value;
                OnPropertyChanged(nameof(ProjectPath));
            }
        }

        public string ProjectUrl
        {
            get => _projectUrl;
            set
            {
                _projectUrl = value;
                OnPropertyChanged(nameof(ProjectUrl));
                OnPropertyChanged(nameof(HasProjectUrl));
                OnPropertyChanged(nameof(ProjectUrlTooltip));
            }
        }

        public bool HasProjectUrl => !string.IsNullOrEmpty(_projectUrl);

        public string ProjectUrlTooltip => $"Open NuGet page: https://www.nuget.org/packages/{PackageName}";

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        private void UpdateStatus()
        {
            if (string.IsNullOrEmpty(CurrentVersion) || string.IsNullOrEmpty(LatestVersion))
            {
                Status = "Unknown";
                return;
            }

            try
            {
                var current = ParseVersion(CurrentVersion);
                var latest = ParseVersion(LatestVersion);

                if (current == null || latest == null)
                {
                    // Fallback to string comparison
                    Status = CurrentVersion.Equals(LatestVersion, StringComparison.OrdinalIgnoreCase)
                        ? "Up to date" : "Outdated";
                    return;
                }

                // Special handling for prerelease versions
                if (IsPreReleaseVersion(CurrentVersion))
                {
                    // If current is prerelease and we have a stable version available
                    if (!IsPreReleaseVersion(LatestVersion))
                    {
                        // Always allow upgrading from prerelease to stable, even if it's a "downgrade"
                        // This is because users often want to move from unstable prerelease to stable
                        Status = "Prerelease → Stable";
                    }
                    else
                    {
                        // Both are prerelease, compare normally
                        var comparison = current.CompareTo(latest);
                        Status = comparison < 0 ? "Outdated" : (comparison == 0 ? "Up to date" : "Prerelease");
                    }
                }
                else
                {
                    // Normal stable version comparison
                    var comparison = current.CompareTo(latest);
                    if (comparison < 0)
                    {
                        Status = "Outdated";
                    }
                    else if (comparison == 0)
                    {
                        Status = "Up to date";
                    }
                    else
                    {
                        Status = "Up to date"; // Current is newer than latest stable
                    }
                }
            }
            catch
            {
                // Handle non-standard version formats
                Status = CurrentVersion.Equals(LatestVersion, StringComparison.OrdinalIgnoreCase)
                    ? "Up to date" : "Outdated";
            }
        }

        private Version? ParseVersion(string versionString)
        {
            // Remove prerelease suffixes for version comparison
            var cleanVersion = versionString.Split('-')[0];
            return Version.TryParse(cleanVersion, out var version) ? version : null;
        }

        private bool IsPreReleaseVersion(string version)
        {
            var prereleaseIndicators = new[]
            {
                "alpha", "beta", "rc", "pre", "preview", "prerelease",
                "dev", "nightly", "snapshot", "unstable", "experimental"
            };

            var lowerVersion = version.ToLowerInvariant();

            // Check for explicit prerelease indicators
            if (prereleaseIndicators.Any(indicator => lowerVersion.Contains(indicator)))
                return true;

            // Check for dash followed by non-numeric content (except build numbers)
            if (lowerVersion.Contains("-"))
            {
                var parts = lowerVersion.Split('-');
                if (parts.Length > 1)
                {
                    var suffix = parts[1];
                    // If suffix is purely numeric, it's likely a build number, not prerelease
                    return !System.Text.RegularExpressions.Regex.IsMatch(suffix, @"^\d+$");
                }
            }

            return false;
        }
    }

    public class PackageReference
    {
        public string Name { get; set; } = string.Empty;
        public string Version { get; set; } = string.Empty;
        public string ProjectPath { get; set; } = string.Empty;
        public string ProjectName { get; set; } = string.Empty;
    }

    public class BackupFileInfo : INotifyPropertyChanged
    {
        private bool _isSelected = false;

        public string BackupPath { get; set; } = string.Empty;
        public string ProjectFileName { get; set; } = string.Empty;
        public string BackupDate { get; set; } = string.Empty;
        public string FileSize { get; set; } = string.Empty;

        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                _isSelected = value;
                OnPropertyChanged(nameof(IsSelected));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
