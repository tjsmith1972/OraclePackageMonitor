using System.Text.Json.Serialization;

namespace OraclePackageMonitor.Models
{
    /// <summary>
    /// Represents a change detected in a package
    /// </summary>
    public class PackageChange
    {
        /// <summary>
        /// When the change was detected
        /// </summary>
        public DateTime ChangeDate { get; set; }

        /// <summary>
        /// Type of change that occurred
        /// </summary>
        public PackageChangeType ChangeType { get; set; }

        /// <summary>
        /// Schema/owner of the package
        /// </summary>
        public string Schema { get; set; } = string.Empty;

        /// <summary>
        /// Name of the package
        /// </summary>
        public string PackageName { get; set; } = string.Empty;

        /// <summary>
        /// Type of package (PACKAGE or PACKAGE BODY)
        /// </summary>
        public string PackageType { get; set; } = string.Empty;

        /// <summary>
        /// Previous status of the package (for modifications)
        /// </summary>
        public string? OldStatus { get; set; }

        /// <summary>
        /// New status of the package (for modifications)
        /// </summary>
        public string? NewStatus { get; set; }

        /// <summary>
        /// Previous last DDL time (for modifications)
        /// </summary>
        public DateTime? OldLastDdlTime { get; set; }

        /// <summary>
        /// New last DDL time (for modifications)
        /// </summary>
        public DateTime? NewLastDdlTime { get; set; }

        /// <summary>
        /// Detailed description of what changed
        /// </summary>
        public string? ChangeDetails { get; set; }

        /// <summary>
        /// Previous object ID (for tracking renames/moves)
        /// </summary>
        public long? OldObjectId { get; set; }

        /// <summary>
        /// New object ID (for tracking renames/moves)
        /// </summary>
        public long? NewObjectId { get; set; }

        /// <summary>
        /// Previous content hash
        /// </summary>
        public string? OldContentHash { get; set; }

        /// <summary>
        /// New content hash
        /// </summary>
        public string? NewContentHash { get; set; }

        /// <summary>
        /// Previous error information (for invalid packages)
        /// </summary>
        public string? OldErrorMessage { get; set; }

        /// <summary>
        /// New error information (for invalid packages)
        /// </summary>
        public string? NewErrorMessage { get; set; }

        /// <summary>
        /// Previous size information
        /// </summary>
        public long? OldSourceSize { get; set; }

        /// <summary>
        /// New size information
        /// </summary>
        public long? NewSourceSize { get; set; }

        /// <summary>
        /// Severity of the change (for alerting purposes)
        /// </summary>
        public ChangeSeverity Severity { get; set; } = ChangeSeverity.Normal;

        /// <summary>
        /// Whether this change has been acknowledged
        /// </summary>
        public bool IsAcknowledged { get; set; }

        /// <summary>
        /// Who acknowledged this change
        /// </summary>
        public string? AcknowledgedBy { get; set; }

        /// <summary>
        /// When this change was acknowledged
        /// </summary>
        public DateTime? AcknowledgedDate { get; set; }

        /// <summary>
        /// Additional metadata about the change
        /// </summary>
        public Dictionary<string, string> Metadata { get; set; } = new Dictionary<string, string>();

        /// <summary>
        /// Unique identifier for the package that changed
        /// </summary>
        [JsonIgnore]
        public string PackageUniqueKey => $"{Schema}.{PackageName}.{PackageType}";

        /// <summary>
        /// Human-readable description of the change
        /// </summary>
        [JsonIgnore]
        public string Description
        {
            get
            {
                return ChangeType switch
                {
                    PackageChangeType.Added => $"New {PackageType.ToLower()} '{Schema}.{PackageName}' was created",
                    PackageChangeType.Modified => $"{PackageType} '{Schema}.{PackageName}' was modified" +
                                                (string.IsNullOrEmpty(ChangeDetails) ? "" : $": {ChangeDetails}"),
                    PackageChangeType.Deleted => $"{PackageType} '{Schema}.{PackageName}' was deleted",
                    PackageChangeType.Invalidated => $"{PackageType} '{Schema}.{PackageName}' became invalid",
                    PackageChangeType.Validated => $"{PackageType} '{Schema}.{PackageName}' became valid",
                    PackageChangeType.Renamed => $"{PackageType} '{Schema}.{PackageName}' was renamed",
                    PackageChangeType.Moved => $"{PackageType} '{PackageName}' was moved to schema '{Schema}'",
                    _ => $"{ChangeType}: {Schema}.{PackageName} ({PackageType})"
                };
            }
        }

        /// <summary>
        /// Returns a string representation of the change
        /// </summary>
        public override string ToString()
        {
            return $"{ChangeDate:yyyy-MM-dd HH:mm:ss} - {Description}";
        }

        /// <summary>
        /// Creates a copy of this PackageChange
        /// </summary>
        public PackageChange Clone()
        {
            return new PackageChange
            {
                ChangeDate = ChangeDate,
                ChangeType = ChangeType,
                Schema = Schema,
                PackageName = PackageName,
                PackageType = PackageType,
                OldStatus = OldStatus,
                NewStatus = NewStatus,
                OldLastDdlTime = OldLastDdlTime,
                NewLastDdlTime = NewLastDdlTime,
                ChangeDetails = ChangeDetails,
                OldObjectId = OldObjectId,
                NewObjectId = NewObjectId,
                OldContentHash = OldContentHash,
                NewContentHash = NewContentHash,
                OldErrorMessage = OldErrorMessage,
                NewErrorMessage = NewErrorMessage,
                OldSourceSize = OldSourceSize,
                NewSourceSize = NewSourceSize,
                Severity = Severity,
                IsAcknowledged = IsAcknowledged,
                AcknowledgedBy = AcknowledgedBy,
                AcknowledgedDate = AcknowledgedDate,
                Metadata = new Dictionary<string, string>(Metadata)
            };
        }
    }

    /// <summary>
    /// Represents the severity of a package change
    /// </summary>
    public enum ChangeSeverity
    {
        /// <summary>
        /// Low priority change
        /// </summary>
        Low,

        /// <summary>
        /// Normal priority change
        /// </summary>
        Normal,

        /// <summary>
        /// High priority change (e.g., package became invalid)
        /// </summary>
        High,

        /// <summary>
        /// Critical change (e.g., critical package deleted)
        /// </summary>
        Critical
    }
}
