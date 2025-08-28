using System.IO;
using System.Net.Http;
using System.Text.Json;

namespace NugetVersionCheck.Services
{
    public class NugetApiService
    {
        private readonly HttpClient _httpClient;
        private const string NugetApiBaseUrl = "https://api.nuget.org/v3-flatcontainer";
        private const string NugetSearchApiUrl = "https://azuresearch-usnc.nuget.org/query";
        private const string NugetRegistrationUrl = "https://api.nuget.org/v3/registration5-semver1";
        private static readonly string LogFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "NugetChecker_Debug.log");

        public NugetApiService()
        {
            // 创建支持系统代理的HttpClientHandler
            var handler = new HttpClientHandler()
            {
                UseDefaultCredentials = true,
                UseProxy = true,
                Proxy = System.Net.WebRequest.GetSystemWebProxy()
            };

            _httpClient = new HttpClient(handler);
            _httpClient.Timeout = TimeSpan.FromSeconds(30); // 增加超时时间
            _httpClient.DefaultRequestHeaders.Add("User-Agent", "NugetVersionChecker/1.0");

            // 初始化日志文件
            LogMessage($"NugetApiService initialized at {DateTime.Now}");
            LogMessage($"Using system proxy: {handler.Proxy != null}");
        }

        private static void LogMessage(string message)
        {
            try
            {
                File.AppendAllText(LogFile, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}\n");
                Console.WriteLine(message); // 同时输出到控制台
            }
            catch
            {
                // 忽略日志错误
            }
        }

        public async Task<PackageVersionInfo?> GetPackageInfoAsync(string packageName)
        {
            try
            {
                // Try multiple sources for package information
                var searchInfo = await GetPackageSearchInfoAsync(packageName);
                var registrationInfo = await GetPackageRegistrationInfoAsync(packageName);
                var versionInfo = await GetPackageVersionsAsync(packageName);

                if (versionInfo != null && versionInfo.Versions.Any())
                {
                    // Find the latest stable version (prefer stable over prerelease)
                    var latestStableVersion = GetLatestStableVersion(versionInfo.Versions);
                    var latestVersion = latestStableVersion ?? versionInfo.Versions.Last();

                    // 优先使用注册API的信息，然后是搜索API
                    var description = registrationInfo?.Description ?? searchInfo?.Description ?? $"Package {packageName}";
                    var published = registrationInfo?.Published ?? searchInfo?.Published;
                    var authors = registrationInfo?.Authors ?? searchInfo?.Authors ?? new List<string>();

                    return new PackageVersionInfo
                    {
                        PackageName = packageName,
                        LatestVersion = latestVersion,
                        LatestStableVersion = latestStableVersion,
                        Versions = versionInfo.Versions,
                        Description = description,
                        Authors = authors,
                        ProjectUrl = searchInfo?.ProjectUrl,
                        Published = published
                    };
                }
            }
            catch (Exception ex)
            {
                LogMessage($"Error getting package info for {packageName}: {ex.Message}");
                LogMessage($"Stack trace: {ex.StackTrace}");
                if (ex.InnerException != null)
                {
                    LogMessage($"Inner exception: {ex.InnerException.Message}");
                }
            }

            return null;
        }

        private string? GetLatestStableVersion(List<string> versions)
        {
            // Filter out prerelease versions (containing alpha, beta, rc, pre, preview, etc.)
            var stableVersions = versions.Where(v => !IsPreReleaseVersion(v)).ToList();

            if (!stableVersions.Any())
                return null;

            // Return the latest stable version
            return stableVersions.Last();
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

        private async Task<PackageVersionsResponse?> GetPackageVersionsAsync(string packageName)
        {
            try
            {
                var url = $"{NugetApiBaseUrl}/{packageName.ToLowerInvariant()}/index.json";
                LogMessage($"Requesting: {url}");

                var response = await _httpClient.GetAsync(url);
                LogMessage($"Response status: {response.StatusCode}");

                if (response.IsSuccessStatusCode)
                {
                    var content = await response.Content.ReadAsStringAsync();
                    LogMessage($"Response content length: {content.Length}");

                    var options = new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    };

                    var result = JsonSerializer.Deserialize<PackageVersionsResponse>(content, options);
                    LogMessage($"Parsed {result?.Versions?.Count ?? 0} versions");
                    return result;
                }
                else
                {
                    LogMessage($"HTTP Error: {response.StatusCode} - {response.ReasonPhrase}");
                }
            }
            catch (Exception ex)
            {
                LogMessage($"Error getting versions for {packageName}: {ex.Message}");
                LogMessage($"Stack trace: {ex.StackTrace}");
            }

            return null;
        }

        private async Task<PackageSearchInfo?> GetPackageSearchInfoAsync(string packageName)
        {
            try
            {
                var url = $"{NugetSearchApiUrl}?q=packageid:{packageName}&take=1";
                LogMessage($"Search URL: {url}");

                var response = await _httpClient.GetAsync(url);
                LogMessage($"Search response status: {response.StatusCode}");

                if (response.IsSuccessStatusCode)
                {
                    var content = await response.Content.ReadAsStringAsync();
                    LogMessage($"Search content length: {content.Length}");

                    var options = new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    };

                    var searchResponse = JsonSerializer.Deserialize<NugetSearchResponse>(content, options);
                    LogMessage($"Search found {searchResponse?.Data?.Count ?? 0} packages");

                    var package = searchResponse?.Data?.FirstOrDefault(p =>
                        string.Equals(p.Id, packageName, StringComparison.OrdinalIgnoreCase));

                    if (package != null)
                    {
                        LogMessage($"Found package: {package.Id}");
                        return new PackageSearchInfo
                        {
                            Description = package.Description,
                            Authors = package.Authors?.ToList() ?? new List<string>(),
                            ProjectUrl = package.ProjectUrl,
                            Published = package.Versions?.LastOrDefault()?.Published
                        };
                    }
                    else
                    {
                        LogMessage($"Package {packageName} not found in search results");
                    }
                }
                else
                {
                    LogMessage($"Search HTTP Error: {response.StatusCode} - {response.ReasonPhrase}");
                }
            }
            catch (Exception ex)
            {
                LogMessage($"Error searching for package {packageName}: {ex.Message}");
                LogMessage($"Stack trace: {ex.StackTrace}");
            }

            return null;
        }

        private async Task<PackageRegistrationInfo?> GetPackageRegistrationInfoAsync(string packageName)
        {
            try
            {
                var url = $"{NugetRegistrationUrl}/{packageName.ToLowerInvariant()}/index.json";
                LogMessage($"Registration URL: {url}");

                var response = await _httpClient.GetAsync(url);
                LogMessage($"Registration response status: {response.StatusCode}");

                if (response.IsSuccessStatusCode)
                {
                    var content = await response.Content.ReadAsStringAsync();
                    LogMessage($"Registration content length: {content.Length}");

                    var options = new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    };

                    var registrationResponse = JsonSerializer.Deserialize<NugetRegistrationResponse>(content, options);

                    if (registrationResponse?.Items?.Any() == true)
                    {
                        var latestItem = registrationResponse.Items.Last();
                        var latestEntry = latestItem.Items?.LastOrDefault();

                        if (latestEntry?.CatalogEntry != null)
                        {
                            LogMessage($"Found registration info for: {packageName}");
                            return new PackageRegistrationInfo
                            {
                                Description = latestEntry.CatalogEntry.Description,
                                Authors = latestEntry.CatalogEntry.Authors?.Split(',').Select(a => a.Trim()).ToList() ?? new List<string>(),
                                Published = latestEntry.CatalogEntry.Published
                            };
                        }
                    }
                }
                else
                {
                    LogMessage($"Registration HTTP Error: {response.StatusCode} - {response.ReasonPhrase}");
                }
            }
            catch (Exception ex)
            {
                LogMessage($"Error getting registration info for {packageName}: {ex.Message}");
            }

            return null;
        }

        public void Dispose()
        {
            _httpClient?.Dispose();
        }
    }

    public class PackageVersionInfo
    {
        public string PackageName { get; set; } = string.Empty;
        public string LatestVersion { get; set; } = string.Empty;
        public string? LatestStableVersion { get; set; }
        public List<string> Versions { get; set; } = new();
        public string Description { get; set; } = string.Empty;
        public List<string> Authors { get; set; } = new();
        public string? ProjectUrl { get; set; }
        public DateTime? Published { get; set; }
    }

    public class PackageSearchInfo
    {
        public string Description { get; set; } = string.Empty;
        public List<string> Authors { get; set; } = new();
        public string? ProjectUrl { get; set; }
        public DateTime? Published { get; set; }
    }

    public class PackageVersionsResponse
    {
        public List<string> Versions { get; set; } = new();
    }

    public class NugetSearchResponse
    {
        public List<NugetPackageData> Data { get; set; } = new();
    }

    public class NugetPackageData
    {
        public string Id { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string[] Authors { get; set; } = Array.Empty<string>();
        public string ProjectUrl { get; set; } = string.Empty;
        public List<NugetVersionData> Versions { get; set; } = new();
    }

    public class NugetVersionData
    {
        public string Version { get; set; } = string.Empty;
        public DateTime Published { get; set; }
    }

    public class PackageRegistrationInfo
    {
        public string Description { get; set; } = string.Empty;
        public List<string> Authors { get; set; } = new();
        public DateTime? Published { get; set; }
    }

    public class NugetRegistrationResponse
    {
        public List<NugetRegistrationItem> Items { get; set; } = new();
    }

    public class NugetRegistrationItem
    {
        public List<NugetRegistrationEntry> Items { get; set; } = new();
    }

    public class NugetRegistrationEntry
    {
        public NugetCatalogEntry CatalogEntry { get; set; } = new();
    }

    public class NugetCatalogEntry
    {
        public string Description { get; set; } = string.Empty;
        public string Authors { get; set; } = string.Empty;
        public DateTime? Published { get; set; }
    }
}
