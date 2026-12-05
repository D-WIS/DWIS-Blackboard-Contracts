using System.Text.Json;
using System.Text.Json.Serialization;

namespace DWIS.Blackboard.Configuration.Security;

/// <summary>The settings of the providers file (the <c>RealTime:Providers</c> or <c>Semantic:Providers</c> section; decision D-82).</summary>
public sealed class ProviderOptions
{
    /// <summary>The JSON file that binds providers to identities; both processes read it at start-up, the lab profile ignores it.</summary>
    public string File { get; set; } = "/config/providers.json";
}

/// <summary>One entry of the providers file: a provider name and the identities allowed to change its manifests and write its variables.</summary>
public sealed record ProviderEntry(string Name, IReadOnlyList<string> Identities);

/// <summary>
/// Which identities may change a provider's manifests and write its provided variables (T-SEC-3, decision D-82): a
/// JSON file <c>{ "providers": [ { "name": "…", "identities": [ "…" ] } ] }</c>, read once at start-up by both
/// processes. An identity is what the real-time process logs for a session: the user name of a <c>UserName</c>
/// token or the subject common name of a client certificate. In the production profile a provider named in the file
/// may be changed only by an identity it lists, and a provider not in the file by nobody; in the lab profile
/// everything is allowed. Names compare exactly (a provider name is the first segment of an IRI).
/// </summary>
public sealed class ProviderBindings
{
    private static readonly JsonSerializerOptions Reading = new(JsonSerializerDefaults.Web) { ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
    private static readonly JsonSerializerOptions Indented = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly Dictionary<string, HashSet<string>> _identities;

    private ProviderBindings(Dictionary<string, HashSet<string>> identities)
    {
        _identities = identities;
    }

    /// <summary>No provider bound: in production nobody may inject; the lab profile allows everything anyway.</summary>
    public static ProviderBindings Empty { get; } = new([]);

    /// <summary>The provider names the file binds.</summary>
    public IReadOnlyCollection<string> Providers => _identities.Keys;

    /// <summary>The identities bound to a provider; empty for a provider the file does not name.</summary>
    public IReadOnlyCollection<string> IdentitiesOf(string provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        return _identities.TryGetValue(provider, out var identities) ? identities : [];
    }

    /// <summary>
    /// Whether <paramref name="identity"/> may change the manifests of <paramref name="provider"/> and write its
    /// variables under <paramref name="profile"/>: always in the lab; in production only when the file binds the
    /// provider to that identity. An empty or null identity (anonymous) is never bound in production.
    /// </summary>
    public bool Allows(string provider, string? identity, SecurityProfile profile)
    {
        ArgumentNullException.ThrowIfNull(provider);
        if (profile == SecurityProfile.Lab)
        {
            return true;
        }
        return !string.IsNullOrWhiteSpace(identity) && _identities.TryGetValue(provider, out var identities) && identities.Contains(identity.Trim());
    }

    /// <summary>Reads the providers file; <paramref name="section"/> names the setting in the messages.</summary>
    /// <exception cref="InvalidOperationException">No file is configured, it does not exist, cannot be read, or is not a providers file.</exception>
    public static ProviderBindings Load(string path, string section = "Providers")
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new InvalidOperationException($"No providers file is configured: set {section}:File (decision D-82).");
        }
        if (!File.Exists(path))
        {
            throw new InvalidOperationException($"The providers file '{path}' does not exist ({section}:File): the production profile binds every provider to the identities allowed to change it; a provider not in the file may be changed by nobody (decision D-82).");
        }
        string text;
        try
        {
            text = File.ReadAllText(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new InvalidOperationException($"The providers file '{path}' could not be read: {e.Message}", e);
        }
        return Parse(text, $"the providers file '{path}'");
    }

    /// <summary>Parses the JSON text of a providers file; <paramref name="origin"/> names it in the messages.</summary>
    /// <exception cref="InvalidOperationException">The text is not a providers file, or an entry is bad.</exception>
    public static ProviderBindings Parse(string text, string origin = "the providers file")
    {
        ArgumentNullException.ThrowIfNull(text);
        Document? document;
        try
        {
            document = JsonSerializer.Deserialize<Document>(text, Reading);
        }
        catch (JsonException e)
        {
            throw new InvalidOperationException($"{origin} is not valid JSON: {e.Message}", e);
        }
        if (document?.Providers is null)
        {
            throw new InvalidOperationException($"{origin} must hold a \"providers\" array.");
        }
        var identities = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var entry in document.Providers)
        {
            if (entry is null || string.IsNullOrWhiteSpace(entry.Name))
            {
                throw new InvalidOperationException($"{origin}: every provider needs a \"name\".");
            }
            var name = entry.Name.Trim();
            if (identities.ContainsKey(name))
            {
                throw new InvalidOperationException($"{origin}: the provider '{name}' appears twice.");
            }
            var bound = new HashSet<string>(StringComparer.Ordinal);
            foreach (var identity in entry.Identities ?? [])
            {
                if (string.IsNullOrWhiteSpace(identity))
                {
                    throw new InvalidOperationException($"{origin}: the provider '{name}' lists an empty identity.");
                }
                bound.Add(identity.Trim());
            }
            identities[name] = bound;
        }
        return new ProviderBindings(identities);
    }

    /// <summary>The JSON text of a file with these bindings, for scripts and the tests.</summary>
    public static string Write(IEnumerable<ProviderEntry> providers)
    {
        ArgumentNullException.ThrowIfNull(providers);
        return JsonSerializer.Serialize(new Document { Providers = providers.Select(p => (Entry?)new Entry { Name = p.Name, Identities = p.Identities.Cast<string?>().ToList() }).ToList() }, Indented);
    }

    private sealed class Document
    {
        [JsonPropertyName("providers")]
        public List<Entry?>? Providers { get; set; }
    }

    private sealed class Entry
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("identities")]
        public List<string?>? Identities { get; set; }
    }
}
