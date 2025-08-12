// Models/AppConfig.cs
using System.ComponentModel.DataAnnotations;

namespace OraclePackageMonitor.Models
{
    public class AppConfig
    {
        [Required]
        public string ConnectionString { get; set; } = string.Empty;

        public int ScanIntervalMinutes { get; set; } = 1440; // 24 hours default

        public string DatabasePath { get; set; } = "packages_database.json";

        public List<string> ExcludedSchemas { get; set; } = new List<string>
        {
            "SYS", "SYSTEM", "DBSNMP", "SYSMAN", "OUTLN"
        };

        public List<string> IncludedSchemas { get; set; } = new List<string>();

        public bool LogChangesToFile { get; set; } = true;

        public string LogFilePath { get; set; } = "package_changes.log";
    }
}
