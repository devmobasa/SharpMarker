namespace SharpMarker.Tooling;

/// <summary>The options of <c>smtool package</c> that several of its commands share.</summary>
public static class PackageOptions
{
    /// <summary>Permit <c>smtool package repos</c> to build unsigned repositories when no GPG key is configured.</summary>
    public const string AllowUnsigned = "--allow-unsigned";

    public const string Archive = "--archive";

    public const string Checksums = "--checksums";

    public const string Development = "--development";

    public const string Distribution = "--distribution";

    public const string DryRun = "--dry-run";

    public const string Identity = "--identity";

    public const string Input = "--input";

    public const string Release = "--release";

    /// <summary>The GitHub repository a release is published in, as <c>OWNER/REPO</c>.</summary>
    public const string Repository = "--repository";

    public const string Revision = "--revision";

    /// <summary>The release tag, which must be <c>v</c> and the release version.</summary>
    public const string Tag = "--tag";

    /// <summary>The Windows job signed every executable and library, which the release notes then say.</summary>
    public const string WindowsSigned = "--windows-signed";
}
