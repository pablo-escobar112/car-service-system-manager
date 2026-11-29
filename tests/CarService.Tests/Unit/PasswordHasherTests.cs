using CarService.Modules.Auth;

namespace CarService.Tests.Unit;

public class PasswordHasherTests
{
    [Fact]
    public void Verify_AcceptsCorrectPassword()
    {
        var hash = PasswordHasher.Hash("Garage-2026");

        Assert.True(PasswordHasher.Verify("Garage-2026", hash));
    }

    [Fact]
    public void Verify_RejectsWrongPassword()
    {
        var hash = PasswordHasher.Hash("Garage-2026");

        Assert.False(PasswordHasher.Verify("garage-2026", hash));
    }

    [Fact]
    public void Hash_UsesRandomSalt()
    {
        Assert.NotEqual(PasswordHasher.Hash("same"), PasswordHasher.Hash("same"));
    }

    [Fact]
    public void Verify_RejectsBrokenHash()
    {
        Assert.False(PasswordHasher.Verify("any", "broken"));
    }
}
