using DWIS.Blackboard.Configuration.Security;

namespace DWIS.Blackboard.Configuration.Tests;

/// <summary>T-SEC-3's bindings (decision D-82): who may change a provider's manifests and write its variables.</summary>
public sealed class ProviderBindingsTests : IDisposable
{
    private const string File = """
        {
          "providers": [
            { "name": "SmartConnect", "identities": [ "smartconnect", "CN-rig-client" ] },
            { "name": "RigOS", "identities": [] }
          ]
        }
        """;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "dwis-providers-" + Guid.NewGuid().ToString("N"));

    public ProviderBindingsTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void In_production_a_bound_identity_is_allowed_and_everybody_else_is_refused()
    {
        var bindings = ProviderBindings.Parse(File);

        bindings.Allows("SmartConnect", "smartconnect", SecurityProfile.Production).Should().BeTrue();
        bindings.Allows("SmartConnect", "CN-rig-client", SecurityProfile.Production).Should().BeTrue();
        bindings.Allows("SmartConnect", "someone", SecurityProfile.Production).Should().BeFalse("the identity is not listed");
        bindings.Allows("SmartConnect", "SmartConnect", SecurityProfile.Production).Should().BeFalse("identities compare exactly");
        bindings.Allows("smartconnect", "smartconnect", SecurityProfile.Production).Should().BeFalse("provider names compare exactly");
        bindings.Allows("RigOS", "smartconnect", SecurityProfile.Production).Should().BeFalse("a provider with no identity may be changed by nobody");
        bindings.Allows("Other", "smartconnect", SecurityProfile.Production).Should().BeFalse("a provider not in the file may be changed by nobody");
        bindings.Allows("SmartConnect", "", SecurityProfile.Production).Should().BeFalse("anonymous is never bound");
        bindings.Allows("SmartConnect", null, SecurityProfile.Production).Should().BeFalse();
    }

    [Fact]
    public void In_the_lab_everything_is_allowed()
    {
        var bindings = ProviderBindings.Parse(File);

        bindings.Allows("Other", "anonymous", SecurityProfile.Lab).Should().BeTrue();
        bindings.Allows("SmartConnect", null, SecurityProfile.Lab).Should().BeTrue();
        ProviderBindings.Empty.Allows("SmartConnect", "smartconnect", SecurityProfile.Lab).Should().BeTrue();
        ProviderBindings.Empty.Allows("SmartConnect", "smartconnect", SecurityProfile.Production).Should().BeFalse();
    }

    [Fact]
    public void The_file_lists_its_providers_and_their_identities()
    {
        var bindings = ProviderBindings.Parse(File);

        bindings.Providers.Should().BeEquivalentTo("SmartConnect", "RigOS");
        bindings.IdentitiesOf("SmartConnect").Should().BeEquivalentTo("smartconnect", "CN-rig-client");
        bindings.IdentitiesOf("RigOS").Should().BeEmpty();
        bindings.IdentitiesOf("Other").Should().BeEmpty();
    }

    [Fact]
    public void A_written_file_reads_back_from_disk()
    {
        var path = Path.Combine(_folder, "providers.json");
        System.IO.File.WriteAllText(path, ProviderBindings.Write([new ProviderEntry("SmartConnect", ["smartconnect"]), new ProviderEntry("RigOS", [])]));

        var loaded = ProviderBindings.Load(path, "Semantic:Providers");

        loaded.Providers.Should().BeEquivalentTo("SmartConnect", "RigOS");
        loaded.Allows("SmartConnect", "smartconnect", SecurityProfile.Production).Should().BeTrue();
    }

    [Fact]
    public void A_missing_or_bad_file_is_refused_with_the_reason()
    {
        var load = () => ProviderBindings.Load("", "RealTime:Providers");
        load.Should().Throw<InvalidOperationException>().WithMessage("*RealTime:Providers:File*");
        var missing = () => ProviderBindings.Load(Path.Combine(_folder, "none.json"), "Semantic:Providers");
        missing.Should().Throw<InvalidOperationException>().WithMessage("*none.json*does not exist*Semantic:Providers:File*nobody*");
        var notJson = () => ProviderBindings.Parse("{ not json");
        notJson.Should().Throw<InvalidOperationException>().WithMessage("*not valid JSON*");
        var noArray = () => ProviderBindings.Parse("""{ "users": [] }""");
        noArray.Should().Throw<InvalidOperationException>().WithMessage("*\"providers\" array*");
        var noName = () => ProviderBindings.Parse("""{ "providers": [ { "identities": [ "a" ] } ] }""");
        noName.Should().Throw<InvalidOperationException>().WithMessage("*needs a \"name\"*");
        var twice = () => ProviderBindings.Parse("""{ "providers": [ { "name": "A", "identities": [] }, { "name": "A" } ] }""");
        twice.Should().Throw<InvalidOperationException>().WithMessage("*'A' appears twice*");
        var empty = () => ProviderBindings.Parse("""{ "providers": [ { "name": "A", "identities": [ " " ] } ] }""");
        empty.Should().Throw<InvalidOperationException>().WithMessage("*'A' lists an empty identity*");
    }
}
