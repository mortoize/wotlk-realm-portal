using System.Security.Cryptography;
using System.Text.RegularExpressions;
using RealmPortal.Contracts;
using RealmPortal.Native.Security;
using Xunit;

namespace RealmPortal.Native.Tests;

public sealed class SecurityRecoveryTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // Fail after the native commit, before the service can record its completion.
    private sealed class InterruptedGameStore(IGameSecurityStore inner) : IGameSecurityStore
    {
        public string Interrupt { get; set; } = "";
        private void After(string action)
        {
            if (Interrupt != action) return;
            Interrupt = "";
            throw new IOException("Simulated connection loss after commit");
        }
        public string MasterKey => inner.MasterKey;
        public Task<bool> IsFactorConfigurationValidAsync(CancellationToken token = default) => inner.IsFactorConfigurationValidAsync(token);
        public Task<GameSecurityAccount?> FindAsync(string account, CancellationToken token = default) => inner.FindAsync(account, token);
        public Task<GameSecurityAccount?> FindIdAsync(string id, CancellationToken token = default) => inner.FindIdAsync(id, token);
        public Task<bool> HasHumanAdminAsync(CancellationToken token = default) => inner.HasHumanAdminAsync(token);
        public async Task<bool> ReplaceFactorAsync(GameSecurityAccount account, byte[]? replacement, CancellationToken token = default)
        { var result = await inner.ReplaceFactorAsync(account, replacement, token); After("factor"); return result; }
        public async Task<bool> ChangeEmailAsync(GameSecurityAccount account, string email, CancellationToken token = default)
        { var result = await inner.ChangeEmailAsync(account, email, token); After("email"); return result; }
        public async Task<bool> ChangePasswordAsync(GameSecurityAccount account, byte[] salt, byte[] verifier, CancellationToken token = default)
        { var result = await inner.ChangePasswordAsync(account, salt, verifier, token); After("password"); return result; }
        public async Task<GameSecurityAccount> CreateAsync(string name, byte[] salt, byte[] verifier, string email, byte[]? factor, bool admin, string bootstrapConnection = "", CancellationToken token = default)
        { var result = await inner.CreateAsync(name, salt, verifier, email, factor, admin, bootstrapConnection, token); After("create"); return result; }
    }

    private static AccountSecurityService Service(SecurityTestContext s, IGameSecurityStore accounts) => new(s.Store, accounts, s.Clock, "Family WotLK", s.Mail);
    private static async Task<string> Link(SecurityTestContext s) => Regex.Match((await s.Store.ReadAsync(Token)).Outbox.Last().Text, @"token=([A-F0-9]{64})").Groups[1].Value;

    [Fact]
    public async Task RegistrationResumesAfterNativeAccountWasCommitted()
    {
        var s = new SecurityTestContext(); await s.ConfigureMail(requireEmail: true);
        var interrupted = new InterruptedGameStore(s.Accounts) { Interrupt = "create" };
        var service = Service(s, interrupted);
        await service.RegisterAsync(new("NEWPLAYER", SecurityTestContext.Password, SecurityTestContext.Password, "new@example.test"), Token);
        var link = await Link(s);
        await Assert.ThrowsAsync<IOException>(() => service.PublicEmailAsync(new("confirm", Token: link), Token));
        var created = (await s.Accounts.FindAsync("NEWPLAYER", Token))!;
        await service.PublicEmailAsync(new("confirm", Token: link), Token);
        Assert.Equal(created.Id, (await s.Accounts.FindAsync("NEWPLAYER", Token))!.Id);
        Assert.True((await service.GetAsync(new("test", created.Id.ToString(), created.Name, false), Token)).EmailVerified);
        Assert.Empty((await s.Store.ReadAsync(Token)).Challenges);
    }

    [Fact]
    public async Task EmailConfirmationResumesAfterNativeEmailWasCommitted()
    {
        var s = new SecurityTestContext(); await s.ConfigureMail(); await s.VerifiedAlice();
        var service = Service(s, new InterruptedGameStore(s.Accounts) { Interrupt = "email" });
        await service.ExecuteAsync(s.Alice, new(SecurityAction.ChangeEmail, SecurityTestContext.Password, Email: "changed@example.test"), Token);
        var link = await Link(s);
        await Assert.ThrowsAsync<IOException>(() => service.PublicEmailAsync(new("confirm", Token: link), Token));
        Assert.Equal("changed@example.test", (await s.Accounts.FindIdAsync("1", Token))!.Email);
        await service.PublicEmailAsync(new("confirm", Token: link), Token);
        Assert.True((await service.GetAsync(s.Alice, Token)).EmailVerified);
        Assert.Equal(2, (await s.Store.ReadAsync(Token)).Outbox.Count(x => x.Kind == "email-changed"));
    }

    [Fact]
    public async Task PasswordResetResumesOnlyWithSameNewPasswordAfterCommit()
    {
        var s = new SecurityTestContext(); await s.ConfigureMail(); await s.VerifiedAlice();
        var service = Service(s, new InterruptedGameStore(s.Accounts) { Interrupt = "password" });
        await service.PublicEmailAsync(new("forgot-password", "ALICE"), Token);
        var link = await Link(s);
        var request = new PublicEmailRequest("reset-password", Token: link, Password: "NewPassword42!", ConfirmPassword: "NewPassword42!");
        await Assert.ThrowsAsync<IOException>(() => service.PublicEmailAsync(request, Token));
        Assert.True((await s.Accounts.FindIdAsync("1", Token))!.PasswordMatches("NewPassword42!"));
        await Assert.ThrowsAsync<DemoException>(() => service.PublicEmailAsync(request with { Password = "DifferentPass1!", ConfirmPassword = "DifferentPass1!" }, Token));
        await service.PublicEmailAsync(request, Token);
        await Assert.ThrowsAsync<DemoException>(() => service.PublicEmailAsync(request, Token));
        Assert.Single((await s.Store.ReadAsync(Token)).Audit, x => x.Action == "password-reset" && x.Result == "completed");
    }

    [Fact]
    public async Task FactorCommitReconcilesOnNextLoginWithoutRestoringOldRecovery()
    {
        var s = new SecurityTestContext(); var (_, oldCodes) = await s.Enroll(); s.Clock.Next();
        var service = Service(s, new InterruptedGameStore(s.Accounts) { Interrupt = "factor" });
        var old = (await s.Accounts.FindIdAsync("1", Token))!;
        var started = await service.ExecuteAsync(s.Alice, new(SecurityAction.BeginTotp, SecurityTestContext.Password, s.Code(old.Totp!)), Token);
        var enrollment = started.Enrollment!; var key = OtpNet.Base32Encoding.ToBytes(enrollment.Secret);
        await Assert.ThrowsAsync<IOException>(() => service.ExecuteAsync(s.Alice, new(SecurityAction.ConfirmTotp, Code: s.Code(key), ChallengeId: enrollment.ChallengeId), Token));
        s.Clock.Next();
        Assert.False(await service.CheckLoginAsync("1", s.Code(key), "", Token));
        Assert.Empty((await s.Store.ReadAsync(Token)).Challenges);
        await Assert.ThrowsAsync<DemoException>(() => service.CheckLoginAsync("1", "", oldCodes[0], Token));
        Assert.Equal(key, (await s.Accounts.FindIdAsync("1", Token))!.Totp);
    }

    [Fact]
    public async Task LocalOperatorRecoveryRequiresHumanGlobalGmAndKeepsVerifiedEmail()
    {
        var s = new SecurityTestContext(); await s.ConfigureMail();
        var admin = (await s.Accounts.FindIdAsync("2", Token))!;
        await s.Store.UpdateAsync(d => { d.Factors[admin.Key] = new() { Fingerprint = admin.FactorFingerprint, VerifiedEmail = admin.Email, RecoveryHashes = ["old-code"] }; return true; }, Token);
        await s.Service.OperatorRecoveryAsync("ADMIN", Token);
        Assert.Null((await s.Accounts.FindIdAsync("2", Token))!.Totp);
        var state = await s.Store.ReadAsync(Token);
        Assert.Empty(state.Factors[admin.Key].RecoveryHashes);
        Assert.Equal(admin.Email, state.Factors[admin.Key].VerifiedEmail);
        Assert.Single(state.Outbox, x => x.Kind == "totp-changed");
        Assert.Equal(new[] { "requested", "completed" }, state.Audit.Where(x => x.Action.StartsWith("totp-break-glass:", StringComparison.Ordinal)).Select(x => x.Result));
        Assert.True(await s.Service.CheckLoginAsync("2", "", "", Token));
        await Assert.ThrowsAsync<DemoException>(() => s.Service.OperatorRecoveryAsync("ALICE", Token));
        s.Accounts.Seed(9, "SOAP", SecurityTestContext.Password, true, factor: RandomNumberGenerator.GetBytes(20), technical: true);
        await Assert.ThrowsAsync<DemoException>(() => s.Service.OperatorRecoveryAsync("SOAP", Token));
        Assert.NotNull((await s.Accounts.FindIdAsync("9", Token))!.Totp);
    }

    [Fact]
    public void MissingInstallationKeyNeverGeneratesAnUnrelatedReplacement()
    {
        var path = Path.Combine(Path.GetTempPath(), "realmportal-keyloss-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            var installation = new InstallationSettings(path); installation.Update(v => v.PublicBaseUrl = "https://portal.example.test");
            var key = Path.Combine(path, "security.key"); File.Delete(key);
            Assert.Throws<InvalidOperationException>(() => new InstallationSettings(path));
            Assert.False(File.Exists(key)); Assert.True(File.Exists(Path.Combine(path, "installation.enc")));
        }
        finally { Directory.Delete(path, true); }
    }
}
