using System.Text.Json.Serialization;

namespace Cails.Cli.Doctor.Types;

/// <summary>
/// Severity outcome of an individual <c>cails doctor</c> environment check.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<DoctorCheckStatus>))]
public enum DoctorCheckStatus
{
    /// <summary>Check satisfied all version and presence requirements.</summary>
    Ok = 0,

    /// <summary>Optional tool or version recommendation was not satisfied.</summary>
    Warn = 1,

    /// <summary>Required SDK or OS WebView runtime prerequisite is missing or incompatible.</summary>
    Error = 2,
}
