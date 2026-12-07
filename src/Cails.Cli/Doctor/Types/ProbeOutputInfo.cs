namespace Cails.Cli.Doctor.Types;

/// <summary>
/// Result of executing an external tool probe command during <c>cails doctor</c>.
/// </summary>
public sealed record ProbeOutputInfo(bool Found, int ExitCode, string StandardOutput, string StandardError);
