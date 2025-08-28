using System.IO;
using System.Xml.Linq;
using NugetVersionCheck.Models;

namespace NugetVersionCheck.Services
{
    public class ProjectParser
    {
        public async Task<List<PackageReference>> ParseProjectsAsync(string rootDirectory)
        {
            var packageReferences = new List<PackageReference>();
            var projectFiles = Directory.GetFiles(rootDirectory, "*.csproj", SearchOption.AllDirectories);

            foreach (var projectFile in projectFiles)
            {
                try
                {
                    var packages = await ParseProjectFileAsync(projectFile);
                    packageReferences.AddRange(packages);
                }
                catch (Exception ex)
                {
                    // Log error but continue with other projects
                    Console.WriteLine($"Error parsing {projectFile}: {ex.Message}");
                }
            }

            return packageReferences;
        }

        public async Task<List<PackageReference>> ParseProjectFileAsync(string projectFilePath)
        {
            var packageReferences = new List<PackageReference>();
            
            if (!File.Exists(projectFilePath))
                return packageReferences;

            try
            {
                var content = await File.ReadAllTextAsync(projectFilePath);
                var doc = XDocument.Parse(content);
                var projectName = Path.GetFileNameWithoutExtension(projectFilePath);

                // Parse PackageReference elements
                var packageElements = doc.Descendants("PackageReference");
                
                foreach (var element in packageElements)
                {
                    var include = element.Attribute("Include")?.Value;
                    var version = element.Attribute("Version")?.Value;

                    // Also check for Version as a child element
                    if (string.IsNullOrEmpty(version))
                    {
                        version = element.Element("Version")?.Value;
                    }

                    if (!string.IsNullOrEmpty(include) && !string.IsNullOrEmpty(version))
                    {
                        packageReferences.Add(new PackageReference
                        {
                            Name = include,
                            Version = version,
                            ProjectPath = projectFilePath,
                            ProjectName = projectName
                        });
                    }
                }

                // Also parse packages.config style references if they exist
                var packagesConfigPath = Path.Combine(Path.GetDirectoryName(projectFilePath)!, "packages.config");
                if (File.Exists(packagesConfigPath))
                {
                    var packagesFromConfig = await ParsePackagesConfigAsync(packagesConfigPath, projectFilePath, projectName);
                    packageReferences.AddRange(packagesFromConfig);
                }
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Failed to parse project file {projectFilePath}: {ex.Message}", ex);
            }

            return packageReferences;
        }

        private async Task<List<PackageReference>> ParsePackagesConfigAsync(string packagesConfigPath, string projectPath, string projectName)
        {
            var packageReferences = new List<PackageReference>();

            try
            {
                var content = await File.ReadAllTextAsync(packagesConfigPath);
                var doc = XDocument.Parse(content);

                var packageElements = doc.Descendants("package");
                
                foreach (var element in packageElements)
                {
                    var id = element.Attribute("id")?.Value;
                    var version = element.Attribute("version")?.Value;

                    if (!string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(version))
                    {
                        packageReferences.Add(new PackageReference
                        {
                            Name = id,
                            Version = version,
                            ProjectPath = projectPath,
                            ProjectName = projectName
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Failed to parse packages.config file {packagesConfigPath}: {ex.Message}", ex);
            }

            return packageReferences;
        }

        public List<string> FindProjectFiles(string rootDirectory)
        {
            if (!Directory.Exists(rootDirectory))
                return new List<string>();

            return Directory.GetFiles(rootDirectory, "*.csproj", SearchOption.AllDirectories).ToList();
        }
    }
}
