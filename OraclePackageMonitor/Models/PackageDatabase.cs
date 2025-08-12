using System.Text.Json.Serialization;

namespace OraclePackageMonitor.Models
{
    /// <summary>
    /// Represents the local database of package information
    /// </summary>
    public class PackageDatabase
    {
        /// <summary>
        /// Database schema version
        /// </summary>
        public string Version { get; set; } = "1.0";

        /// <summary>
        /// When the database was created
        /// </summary>
        public DateTime Created { get; set; }

        /// <summary>
        /// When the database was last updated
        /// </summary>
        public DateTime LastUpdated { get; set; }

        /// <summary>
        /// When the last scan was performed
        /// </summary>
        public DateTime LastScan { get; set; }

        /// <summary>
        /// When the last full scan was performed
        /// </summary>
        public DateTime LastFullScan { get; set; }

        /// <summary>
        /// Total number of packages in the database
        /// </summary>
        public int TotalPackages { get; set; }

        /// <summary>
        /// List of all packages
        /// </summary>
        public List<PackageInfo> Packages { get; set; } = new List<PackageInfo>();

        /// <summary>
        /// Database statistics
        /// </summary>
        public DatabaseStatistics Statistics { get; set; } = new DatabaseStatistics();

        /// <summary>
        /// Recent changes (optional - for keeping change history)
        /// </summary>
        public List<PackageChange> RecentChanges { get; set; } = new List<PackageChange>();

        /// <summary>
        /// Configuration settings stored in database
        /// </summary>
        public Dictionary<string, string> Settings { get; set; } = new Dictionary<string, string>();
    }

    /// <summary>
    /// Statistics about the package database
    /// </summary>
    public class DatabaseStatistics
    {
        /// <summary>
        /// Total number of scans performed
        /// </summary>
        public long TotalScans { get; set; }

        /// <summary>
        /// Number of changes detected in the last scan
        /// </summary>
        public int LastScanChanges { get; set; }

        /// <summary>
        /// Total number of changes detected since database creation
        /// </summary>
        public long TotalChangesDetected { get; set; }

        /// <summary>
        /// Total packages added
        /// </summary>
        public long TotalPackagesAdded { get; set; }

        /// <summary>
        /// Total packages modified
        /// </summary>
        public long TotalPackagesModified { get; set; }

        /// <summary>
        /// Total packages deleted
        /// </summary>
        public long TotalPackagesDeleted { get; set; }

        /// <summary>
        /// Number of different schemas
        /// </summary>
        public int SchemaCount { get; set; }

        /// <summary>
        /// Schema with the most packages
        /// </summary>
        public string LargestSchema { get; set; } = string.Empty;

        /// <summary>
        /// Number of valid packages
        /// </summary>
        public int ValidPackages { get; set; }

        /// <summary>
        /// Number of invalid packages
        /// </summary>
        public int InvalidPackages { get; set; }

        /// <summary>
        /// Average time between scans
        /// </summary>
        public TimeSpan AverageScanInterval { get; set; }

        /// <summary>
        /// When statistics were last calculated
        /// </summary>
        public DateTime LastCalculated { get; set; } = DateTime.Now;
    }
}
