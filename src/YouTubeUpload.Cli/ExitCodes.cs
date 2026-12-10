namespace YouTubeUpload.Cli;

public static class ExitCodes
{
    public const int Success = 0;

    /// <summary>The upload or an API call failed, or the confirmation was declined.</summary>
    public const int Error = 1;

    /// <summary>Invalid input: bad metadata or options, a missing required value, or a missing --yes without prompts.</summary>
    public const int InvalidInput = 2;

    /// <summary>Authentication is required or failed.</summary>
    public const int AuthenticationError = 3;

    /// <summary>Cancelled with Ctrl+C.</summary>
    public const int Cancelled = 130;
}
