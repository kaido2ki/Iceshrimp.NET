namespace Iceshrimp.Frontend.Core.Miscellaneous;

public static class Constants
{
    // To ensure compliance with the license of this project, adjust the link below if you are distributing a modified copy
    public const string RepositoryUrl = "https://iceshrimp.dev/iceshrimp/Iceshrimp.NET";

    // When a git commit ID is appended, this URL should point to the source tree as that commit. Used by Akkoma-FE
    public const string CommitUrl = $"{RepositoryUrl}/src/commit/";

    // Leave this as-is if you're running upstream code, or your fork does not have any meaningful behavioral changes, otherwise please link to your own issue tracker here
    public const string IssueTrackerUrl = "https://issues.iceshrimp.dev";

    // Leave this as-is, unless you've forked the project & want to reference your own website / repository (irrelevant for license compliance)
    public const string ProjectHomepageUrl = "https://iceshrimp.dev/iceshrimp/Iceshrimp.NET";

    // Leave this as-is if you're running upstream code, or your fork does not have any meaningful behavioral changes, otherwise please link to your own support chat here
    public const string SupportChatUrl = "https://chat.iceshrimp.dev";

    public static readonly string[]
        CommonImageExtensions = [".png", ".gif", ".jpeg", ".jpg", ".apng", ".bmp", ".tiff", ".avif", ".webp", ".jxl"];

    public static readonly string[] CommonAudioExtensions = [".opus", ".ogg", ".m4a", ".mp3", ".flac", ".wav"];

    public static readonly string[] CommonVideoExtensions = [".mov", ".mp4", ".webm", ".mkv"];
}
