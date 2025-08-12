namespace OraclePackageMonitor.Models
{
    /// <summary>
    /// Represents the type of change that occurred to a package
    /// </summary>
    public enum PackageChangeType
    {
        /// <summary>
        /// A new package was added
        /// </summary>
        Added,

        /// <summary>
        /// An existing package was modified
        /// </summary>
        Modified,

        /// <summary>
        /// A package was deleted/dropped
        /// </summary>
        Deleted,

        /// <summary>
        /// A package became invalid
        /// </summary>
        Invalidated,

        /// <summary>
        /// A package became valid (was recompiled successfully)
        /// </summary>
        Validated,

        /// <summary>
        /// A package was renamed
        /// </summary>
        Renamed,

        /// <summary>
        /// A package was moved to a different schema
        /// </summary>
        Moved
    }
}
