using System.IO;
using System.Text.RegularExpressions;
using NugetVersionCheck.Models;

namespace NugetVersionCheck.Services
{
    public class PackageUpdater
    {
        private string _rootDirectory = string.Empty;

        public async Task<List<UpdateResult>> UpdatePackagesAsync(List<PackageInfo> packages, IProgress<string>? progress = null)
        {
            return await UpdatePackagesAsync(packages, string.Empty, progress);
        }

        public async Task<List<UpdateResult>> UpdatePackagesAsync(List<PackageInfo> packages, string rootDirectory, IProgress<string>? progress = null)
        {
            return await UpdatePackagesAsync(packages, rootDirectory, true, progress);
        }

        public async Task<List<UpdateResult>> UpdatePackagesAsync(List<PackageInfo> packages, string rootDirectory, bool createBackup, IProgress<string>? progress = null)
        {
            _rootDirectory = rootDirectory;
            var results = new List<UpdateResult>();
            var projectGroups = packages.GroupBy(p => p.ProjectName).ToList();

            foreach (var projectGroup in projectGroups)
            {
                var projectName = projectGroup.Key;
                progress?.Report($"Updating packages in project: {projectName}");

                try
                {
                    var projectResults = await UpdateProjectPackagesAsync(projectGroup.ToList(), createBackup, progress);
                    results.AddRange(projectResults);
                }
                catch (Exception ex)
                {
                    foreach (var package in projectGroup)
                    {
                        results.Add(new UpdateResult
                        {
                            PackageName = package.PackageName,
                            ProjectName = package.ProjectName,
                            Success = false,
                            ErrorMessage = $"Project update failed: {ex.Message}"
                        });
                    }
                }
            }

            return results;
        }

        private async Task<List<UpdateResult>> UpdateProjectPackagesAsync(List<PackageInfo> packages, bool createBackup, IProgress<string>? progress = null)
        {
            var results = new List<UpdateResult>();
            
            if (!packages.Any())
                return results;

            // Get the project file path from the first package (they should all be from the same project)
            var firstPackage = packages.First();
            var projectPath = firstPackage.ProjectPath;

            if (string.IsNullOrEmpty(projectPath) || !File.Exists(projectPath))
            {
                foreach (var package in packages)
                {
                    results.Add(new UpdateResult
                    {
                        PackageName = package.PackageName,
                        ProjectName = package.ProjectName,
                        Success = false,
                        ErrorMessage = "Project file not found"
                    });
                }
                return results;
            }

            try
            {
                progress?.Report($"Reading project file: {Path.GetFileName(projectPath)}");
                var originalContent = await File.ReadAllTextAsync(projectPath);
                var updatedContent = originalContent;
                bool hasChanges = false;

                foreach (var package in packages)
                {
                    progress?.Report($"Updating {package.PackageName} to version {package.LatestVersion}");

                    try
                    {
                        var (updated, newContent) = UpdatePackageInContent(updatedContent, package);
                        if (updated)
                        {
                            updatedContent = newContent;
                            hasChanges = true;
                            results.Add(new UpdateResult
                            {
                                PackageName = package.PackageName,
                                ProjectName = package.ProjectName,
                                OldVersion = package.CurrentVersion,
                                NewVersion = package.LatestVersion,
                                Success = true
                            });
                        }
                        else
                        {
                            results.Add(new UpdateResult
                            {
                                PackageName = package.PackageName,
                                ProjectName = package.ProjectName,
                                Success = false,
                                ErrorMessage = "Package reference not found in project file"
                            });
                        }
                    }
                    catch (Exception ex)
                    {
                        results.Add(new UpdateResult
                        {
                            PackageName = package.PackageName,
                            ProjectName = package.ProjectName,
                            Success = false,
                            ErrorMessage = ex.Message
                        });
                    }
                }

                if (hasChanges)
                {
                    progress?.Report($"Saving updated project file: {Path.GetFileName(projectPath)}");

                    // Create backup if requested
                    if (createBackup)
                    {
                        var backupPath = projectPath + $".backup_{DateTime.Now:yyyyMMdd_HHmmss}";
                        File.Copy(projectPath, backupPath);
                        progress?.Report($"Backup created: {Path.GetFileName(backupPath)}");
                    }

                    // Save updated project file with preserved formatting
                    await File.WriteAllTextAsync(projectPath, updatedContent);

                    var backupMessage = createBackup ? " Backup created." : " No backup created.";
                    progress?.Report($"Project file updated.{backupMessage}");
                }
            }
            catch (Exception ex)
            {
                foreach (var package in packages.Where(p => !results.Any(r => r.PackageName == p.PackageName)))
                {
                    results.Add(new UpdateResult
                    {
                        PackageName = package.PackageName,
                        ProjectName = package.ProjectName,
                        Success = false,
                        ErrorMessage = $"Failed to update project file: {ex.Message}"
                    });
                }
            }

            return results;
        }

        private (bool updated, string content) UpdatePackageInContent(string content, PackageInfo package)
        {
            var lines = content.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
            bool updated = false;

            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i];

                // Check if this line contains a PackageReference for our package
                if (line.Contains("PackageReference") &&
                    line.Contains($"Include=\"{package.PackageName}\"", StringComparison.OrdinalIgnoreCase))
                {
                    // Pattern 1: Version as attribute on same line
                    // <PackageReference Include="PackageName" Version="1.0.0" />
                    var versionAttributePattern = @"Version\s*=\s*""[^""]*""";
                    if (Regex.IsMatch(line, versionAttributePattern))
                    {
                        lines[i] = Regex.Replace(
                            line,
                            versionAttributePattern,
                            $"Version=\"{package.LatestVersion}\"");
                        updated = true;
                    }
                    // Pattern 2: Self-closing tag without Version attribute - need to check next lines for Version element
                    else if (line.TrimEnd().EndsWith(">") && !line.TrimEnd().EndsWith("/>"))
                    {
                        // Look for Version element in subsequent lines
                        for (int j = i + 1; j < lines.Length; j++)
                        {
                            if (lines[j].Contains("</PackageReference>"))
                                break;

                            if (lines[j].Contains("<Version>"))
                            {
                                // Pattern: <Version>1.0.0</Version>
                                var versionElementPattern = @"<Version>[^<]*</Version>";
                                if (Regex.IsMatch(lines[j], versionElementPattern))
                                {
                                    lines[j] = Regex.Replace(
                                        lines[j],
                                        versionElementPattern,
                                        $"<Version>{package.LatestVersion}</Version>");
                                    updated = true;
                                    break;
                                }
                            }
                        }
                    }
                }
            }

            return (updated, string.Join(Environment.NewLine, lines));
        }


    }

    public class UpdateResult
    {
        public string PackageName { get; set; } = string.Empty;
        public string ProjectName { get; set; } = string.Empty;
        public string OldVersion { get; set; } = string.Empty;
        public string NewVersion { get; set; } = string.Empty;
        public bool Success { get; set; }
        public string ErrorMessage { get; set; } = string.Empty;
    }
}
