using DWIS.Blackboard.Configuration.Security;

namespace DWIS.Blackboard.Configuration.Tests;

/// <summary>The profile name shared by both hosts (specification section 7, decision D-69; moved here by M6.3, note 79).</summary>
public sealed class SecurityProfileTests
{
    [Theory]
    [InlineData(null, SecurityProfile.Production)]
    [InlineData("", SecurityProfile.Production)]
    [InlineData("production", SecurityProfile.Production)]
    [InlineData("Lab", SecurityProfile.Lab)]
    [InlineData(" lab ", SecurityProfile.Lab)]
    public void The_profile_name_is_production_unless_it_says_lab(string? name, SecurityProfile expected)
    {
        SecurityProfiles.Parse(name).Should().Be(expected);
    }

    [Fact]
    public void An_unknown_profile_name_is_refused_with_the_two_names()
    {
        var parse = () => SecurityProfiles.Parse("staging");
        parse.Should().Throw<ArgumentException>().WithMessage("*'staging'*'production'*'lab'*");
    }

    [Fact]
    public void The_plain_environment_variable_is_read_trimmed_or_not_at_all()
    {
        var before = Environment.GetEnvironmentVariable(SecurityProfiles.EnvironmentVariable);
        try
        {
            Environment.SetEnvironmentVariable(SecurityProfiles.EnvironmentVariable, " lab ");
            SecurityProfiles.FromEnvironment().Should().Be("lab");
            Environment.SetEnvironmentVariable(SecurityProfiles.EnvironmentVariable, "  ");
            SecurityProfiles.FromEnvironment().Should().BeNull();
        }
        finally
        {
            Environment.SetEnvironmentVariable(SecurityProfiles.EnvironmentVariable, before);
        }
    }
}
