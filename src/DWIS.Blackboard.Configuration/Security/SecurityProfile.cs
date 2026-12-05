namespace DWIS.Blackboard.Configuration.Security;

/// <summary>The security profile of a process (specification section 7, R-SEC-3; Appendix E.3 and E.4). One enum for both hosts (note 79, M6.3).</summary>
public enum SecurityProfile
{
    /// <summary>
    /// Appendix E.3. The real-time process: encrypted endpoints only, a user name and password or a client certificate,
    /// the mounted deployment certificate, nothing accepted on trust. The semantic service: TLS on both ports from the
    /// deployment certificate, the client certificate required, the store over HTTPS with a password (D-72).
    /// </summary>
    Production,

    /// <summary>
    /// Appendix E.4. The real-time process: a <c>None</c> endpoint, anonymous users, a self-signed certificate, every
    /// client certificate accepted. The semantic service: plain HTTP on both ports and towards the store. Announced in
    /// the log and the server description (T-SEC-5).
    /// </summary>
    Lab,
}

/// <summary>Reads the profile name of <c>DWIS_PROFILE</c>, <c>RealTime:Profile</c> or <c>Semantic:Profile</c> (decision D-69).</summary>
public static class SecurityProfiles
{
    /// <summary>The plain environment variable that selects the profile of every process of a Blackboard (R-SEC-3, D-69).</summary>
    public const string EnvironmentVariable = "DWIS_PROFILE";

    /// <summary>The name of the production profile, the default.</summary>
    public const string ProductionName = "production";

    /// <summary>The name of the lab profile.</summary>
    public const string LabName = "lab";

    /// <summary>Parses a profile name; empty means production; any other name is refused.</summary>
    /// <exception cref="ArgumentException">The name is neither <c>production</c> nor <c>lab</c>.</exception>
    public static SecurityProfile Parse(string? name)
    {
        var value = (name ?? "").Trim();
        if (value.Length == 0 || value.Equals(ProductionName, StringComparison.OrdinalIgnoreCase))
        {
            return SecurityProfile.Production;
        }
        if (value.Equals(LabName, StringComparison.OrdinalIgnoreCase))
        {
            return SecurityProfile.Lab;
        }
        throw new ArgumentException($"Unknown security profile '{value}': use '{ProductionName}' (the default) or '{LabName}' (specification section 7, R-SEC-3).", nameof(name));
    }

    /// <summary>The profile name of the plain environment variable, or null when it is not set (the default of the <c>Profile</c> setting, D-69).</summary>
    public static string? FromEnvironment()
    {
        var value = Environment.GetEnvironmentVariable(EnvironmentVariable);
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
