using System.Collections.Concurrent;
using NugetVersionCheck.Models;

namespace NugetVersionCheck.Services
{
    public class PackageChecker
    {
        private readonly ProjectParser _projectParser;
        private readonly NugetApiService _nugetApiService;

        public PackageChecker()
        {
            _projectParser = new ProjectParser();
            _nugetApiService = new NugetApiService();
        }

        public async Task<List<PackageInfo>> CheckPackagesAsync(string rootDirectory, IProgress<string>? progress = null)
        {
            var results = new List<PackageInfo>();

            try
            {
                progress?.Report("Scanning for project files...");
                var projectFiles = _projectParser.FindProjectFiles(rootDirectory);
                
                if (!projectFiles.Any())
                {
                    progress?.Report("No .csproj files found in the specified directory.");
                    return results;
                }

                progress?.Report($"Found {projectFiles.Count} project file(s). Parsing package references...");
                
                var allPackageReferences = await _projectParser.ParseProjectsAsync(rootDirectory);
                
                if (!allPackageReferences.Any())
                {
                    progress?.Report("No NuGet package references found.");
                    return results;
                }

                progress?.Report($"Found {allPackageReferences.Count} package reference(s). Checking versions...");

                // Group packages by name to avoid duplicate API calls
                var uniquePackages = allPackageReferences
                    .GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

                var packageInfoCache = new ConcurrentDictionary<string, PackageVersionInfo?>(StringComparer.OrdinalIgnoreCase);
                var semaphore = new SemaphoreSlim(5); // Limit concurrent API calls

                var tasks = uniquePackages.Keys.Select(async packageName =>
                {
                    await semaphore.WaitAsync();
                    try
                    {
                        progress?.Report($"Checking {packageName}...");
                        var packageInfo = await _nugetApiService.GetPackageInfoAsync(packageName);
                        packageInfoCache.TryAdd(packageName, packageInfo);
                    }
                    finally
                    {
                        semaphore.Release();
                    }
                });

                await Task.WhenAll(tasks);

                progress?.Report("Processing results...");

                // Create PackageInfo objects for each package reference
                foreach (var packageRef in allPackageReferences)
                {
                    var packageInfo = new PackageInfo
                    {
                        ProjectName = packageRef.ProjectName,
                        PackageName = packageRef.Name,
                        CurrentVersion = packageRef.Version,
                        ProjectPath = packageRef.ProjectPath
                    };

                    if (packageInfoCache.TryGetValue(packageRef.Name, out var versionInfo) && versionInfo != null)
                    {
                        // Prefer stable version over prerelease
                        packageInfo.LatestVersion = versionInfo.LatestStableVersion ?? versionInfo.LatestVersion;
                        packageInfo.Description = versionInfo.Description;
                        packageInfo.ReleaseDate = versionInfo.Published;
                        // 总是设置NuGet包页面链接
                        packageInfo.ProjectUrl = $"https://www.nuget.org/packages/{packageRef.Name}";
                    }
                    else
                    {
                        packageInfo.LatestVersion = "Unknown";
                        packageInfo.Status = "Error";
                        packageInfo.Description = "Failed to retrieve package information";
                        // 即使获取失败，也设置NuGet包页面链接
                        packageInfo.ProjectUrl = $"https://www.nuget.org/packages/{packageRef.Name}";
                    }

                    results.Add(packageInfo);
                }

                progress?.Report($"Completed checking {results.Count} package references.");
            }
            catch (Exception ex)
            {
                progress?.Report($"Error: {ex.Message}");
                throw;
            }

            return results.OrderBy(r => r.ProjectName).ThenBy(r => r.PackageName).ToList();
        }

        public async Task<PackageInfo?> CheckSinglePackageAsync(string packageName, string currentVersion, string projectName)
        {
            try
            {
                var versionInfo = await _nugetApiService.GetPackageInfoAsync(packageName);
                
                if (versionInfo != null)
                {
                    return new PackageInfo
                    {
                        ProjectName = projectName,
                        PackageName = packageName,
                        CurrentVersion = currentVersion,
                        LatestVersion = versionInfo.LatestVersion,
                        Description = versionInfo.Description,
                        ReleaseDate = versionInfo.Published,
                        ProjectUrl = $"https://www.nuget.org/packages/{packageName}"
                    };
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error checking package {packageName}: {ex.Message}");
            }

            return new PackageInfo
            {
                ProjectName = projectName,
                PackageName = packageName,
                CurrentVersion = currentVersion,
                LatestVersion = "Unknown",
                Status = "Error",
                Description = "Failed to retrieve package information",
                ProjectUrl = $"https://www.nuget.org/packages/{packageName}"
            };
        }

        public void Dispose()
        {
            _nugetApiService?.Dispose();
        }
    }
}
