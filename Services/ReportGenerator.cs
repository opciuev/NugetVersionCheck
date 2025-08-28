using System.IO;
using System.Text;
using System.Text.Json;
using NugetVersionCheck.Models;

namespace NugetVersionCheck.Services
{
    public class ReportGenerator
    {
        public void GenerateHtmlReport(List<PackageInfo> packages, string filePath)
        {
            var html = GenerateHtmlContent(packages);
            File.WriteAllText(filePath, html, Encoding.UTF8);
        }

        public void GenerateJsonReport(List<PackageInfo> packages, string filePath)
        {
            var reportData = new
            {
                GeneratedAt = DateTime.Now,
                Summary = new
                {
                    TotalPackages = packages.Count,
                    OutdatedPackages = packages.Count(p => p.Status == "Outdated"),
                    UpToDatePackages = packages.Count(p => p.Status == "Up to date"),
                    ErrorPackages = packages.Count(p => p.Status == "Error"),
                    Projects = packages.Select(p => p.ProjectName).Distinct().Count()
                },
                Packages = packages.Select(p => new
                {
                    p.ProjectName,
                    p.PackageName,
                    p.CurrentVersion,
                    p.LatestVersion,
                    p.Status,
                    ReleaseDate = p.ReleaseDate?.ToString("yyyy-MM-dd"),
                    p.Description
                }).ToList()
            };

            var options = new JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            };

            var json = JsonSerializer.Serialize(reportData, options);
            File.WriteAllText(filePath, json, Encoding.UTF8);
        }

        private string GenerateHtmlContent(List<PackageInfo> packages)
        {
            var sb = new StringBuilder();
            var outdatedCount = packages.Count(p => p.Status == "Outdated");
            var upToDateCount = packages.Count(p => p.Status == "Up to date");
            var errorCount = packages.Count(p => p.Status == "Error");
            var projectCount = packages.Select(p => p.ProjectName).Distinct().Count();

            sb.AppendLine("<!DOCTYPE html>");
            sb.AppendLine("<html lang=\"en\">");
            sb.AppendLine("<head>");
            sb.AppendLine("    <meta charset=\"UTF-8\">");
            sb.AppendLine("    <meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\">");
            sb.AppendLine("    <title>NuGet Package Version Report</title>");
            sb.AppendLine("    <style>");
            sb.AppendLine(GetCssStyles());
            sb.AppendLine("    </style>");
            sb.AppendLine("</head>");
            sb.AppendLine("<body>");
            
            // Header
            sb.AppendLine("    <div class=\"header\">");
            sb.AppendLine("        <h1>NuGet Package Version Report</h1>");
            sb.AppendLine($"        <p>Generated on {DateTime.Now:yyyy-MM-dd HH:mm:ss}</p>");
            sb.AppendLine("    </div>");

            // Summary
            sb.AppendLine("    <div class=\"summary\">");
            sb.AppendLine("        <h2>Summary</h2>");
            sb.AppendLine("        <div class=\"summary-grid\">");
            sb.AppendLine($"            <div class=\"summary-item\"><span class=\"label\">Total Projects:</span> <span class=\"value\">{projectCount}</span></div>");
            sb.AppendLine($"            <div class=\"summary-item\"><span class=\"label\">Total Packages:</span> <span class=\"value\">{packages.Count}</span></div>");
            sb.AppendLine($"            <div class=\"summary-item outdated\"><span class=\"label\">Outdated:</span> <span class=\"value\">{outdatedCount}</span></div>");
            sb.AppendLine($"            <div class=\"summary-item up-to-date\"><span class=\"label\">Up to Date:</span> <span class=\"value\">{upToDateCount}</span></div>");
            sb.AppendLine($"            <div class=\"summary-item error\"><span class=\"label\">Errors:</span> <span class=\"value\">{errorCount}</span></div>");
            sb.AppendLine("        </div>");
            sb.AppendLine("    </div>");

            // Packages table
            sb.AppendLine("    <div class=\"packages\">");
            sb.AppendLine("        <h2>Package Details</h2>");
            sb.AppendLine("        <table>");
            sb.AppendLine("            <thead>");
            sb.AppendLine("                <tr>");
            sb.AppendLine("                    <th>Project</th>");
            sb.AppendLine("                    <th>Package Name</th>");
            sb.AppendLine("                    <th>Current Version</th>");
            sb.AppendLine("                    <th>Latest Version</th>");
            sb.AppendLine("                    <th>Status</th>");
            sb.AppendLine("                    <th>Release Date</th>");
            sb.AppendLine("                    <th>Description</th>");
            sb.AppendLine("                </tr>");
            sb.AppendLine("            </thead>");
            sb.AppendLine("            <tbody>");

            foreach (var package in packages.OrderBy(p => p.ProjectName).ThenBy(p => p.PackageName))
            {
                var statusClass = package.Status.ToLower().Replace(" ", "-");
                var releaseDate = package.ReleaseDate?.ToString("yyyy-MM-dd") ?? "N/A";
                
                sb.AppendLine("                <tr>");
                sb.AppendLine($"                    <td>{EscapeHtml(package.ProjectName)}</td>");
                sb.AppendLine($"                    <td>{EscapeHtml(package.PackageName)}</td>");
                sb.AppendLine($"                    <td>{EscapeHtml(package.CurrentVersion)}</td>");
                sb.AppendLine($"                    <td>{EscapeHtml(package.LatestVersion)}</td>");
                sb.AppendLine($"                    <td class=\"status {statusClass}\">{EscapeHtml(package.Status)}</td>");
                sb.AppendLine($"                    <td>{releaseDate}</td>");
                sb.AppendLine($"                    <td class=\"description\">{EscapeHtml(package.Description)}</td>");
                sb.AppendLine("                </tr>");
            }

            sb.AppendLine("            </tbody>");
            sb.AppendLine("        </table>");
            sb.AppendLine("    </div>");
            sb.AppendLine("</body>");
            sb.AppendLine("</html>");

            return sb.ToString();
        }

        private string GetCssStyles()
        {
            return @"
        body {
            font-family: 'Segoe UI', Tahoma, Geneva, Verdana, sans-serif;
            margin: 0;
            padding: 20px;
            background-color: #f5f5f5;
            color: #333;
        }
        
        .header {
            background: linear-gradient(135deg, #667eea 0%, #764ba2 100%);
            color: white;
            padding: 30px;
            border-radius: 10px;
            margin-bottom: 30px;
            text-align: center;
        }
        
        .header h1 {
            margin: 0;
            font-size: 2.5em;
            font-weight: 300;
        }
        
        .header p {
            margin: 10px 0 0 0;
            opacity: 0.9;
        }
        
        .summary {
            background: white;
            padding: 25px;
            border-radius: 10px;
            margin-bottom: 30px;
            box-shadow: 0 2px 10px rgba(0,0,0,0.1);
        }
        
        .summary h2 {
            margin-top: 0;
            color: #333;
            border-bottom: 2px solid #667eea;
            padding-bottom: 10px;
        }
        
        .summary-grid {
            display: grid;
            grid-template-columns: repeat(auto-fit, minmax(200px, 1fr));
            gap: 15px;
            margin-top: 20px;
        }
        
        .summary-item {
            padding: 15px;
            border-radius: 8px;
            background: #f8f9fa;
            border-left: 4px solid #667eea;
        }
        
        .summary-item.outdated {
            border-left-color: #dc3545;
            background: #fff5f5;
        }
        
        .summary-item.up-to-date {
            border-left-color: #28a745;
            background: #f8fff8;
        }
        
        .summary-item.error {
            border-left-color: #ffc107;
            background: #fffdf5;
        }
        
        .summary-item .label {
            font-weight: 600;
            color: #666;
        }
        
        .summary-item .value {
            font-size: 1.2em;
            font-weight: bold;
            color: #333;
        }
        
        .packages {
            background: white;
            padding: 25px;
            border-radius: 10px;
            box-shadow: 0 2px 10px rgba(0,0,0,0.1);
        }
        
        .packages h2 {
            margin-top: 0;
            color: #333;
            border-bottom: 2px solid #667eea;
            padding-bottom: 10px;
        }
        
        table {
            width: 100%;
            border-collapse: collapse;
            margin-top: 20px;
        }
        
        th, td {
            padding: 12px;
            text-align: left;
            border-bottom: 1px solid #ddd;
        }
        
        th {
            background-color: #667eea;
            color: white;
            font-weight: 600;
            position: sticky;
            top: 0;
        }
        
        tr:hover {
            background-color: #f8f9fa;
        }
        
        .status {
            font-weight: bold;
            padding: 6px 12px;
            border-radius: 20px;
            text-align: center;
        }
        
        .status.outdated {
            background-color: #dc3545;
            color: white;
        }
        
        .status.up-to-date {
            background-color: #28a745;
            color: white;
        }
        
        .status.error {
            background-color: #ffc107;
            color: #333;
        }
        
        .description {
            max-width: 300px;
            word-wrap: break-word;
            font-size: 0.9em;
            color: #666;
        }
        
        @media (max-width: 768px) {
            body {
                padding: 10px;
            }
            
            .header h1 {
                font-size: 2em;
            }
            
            table {
                font-size: 0.9em;
            }
            
            th, td {
                padding: 8px;
            }
        }";
        }

        private string EscapeHtml(string text)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;

            return text.Replace("&", "&amp;")
                      .Replace("<", "&lt;")
                      .Replace(">", "&gt;")
                      .Replace("\"", "&quot;")
                      .Replace("'", "&#39;");
        }
    }
}
