using Microsoft.Extensions.Logging.Abstractions;
using Patika.Application.Abstractions;
using Patika.Application.Auth;
using Patika.Domain.Entities;

namespace Patika.Application.Tests;

public partial class AuthServiceTests
{
    // ─── Sahte (fake) bağımlılıklar: veritabanı ve kriptografi olmadan servisin mantığını test ederiz ───

    private sealed class FakeUsers : IUserRepository
    {
        public List<User> All { get; } = [];
        public Task<bool> UserNameExistsAsync(string n, CancellationToken ct = default) => Task.FromResult(All.Any(u => u.NormalizedUserName == n));
        public Task<bool> EmailExistsAsync(string n, CancellationToken ct = default) => Task.FromResult(All.Any(u => u.NormalizedEmail == n));
        public Task<User?> FindByLoginAsync(string n, CancellationToken ct = default) =>
            Task.FromResult(All.FirstOrDefault(u => u.NormalizedUserName == n || u.NormalizedEmail == n));
        public Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default) => Task.FromResult(All.FirstOrDefault(u => u.Id == id));
        public Task AddAsync(User user, CancellationToken ct = default) { All.Add(user); return Task.CompletedTask; }
        public Task<int?> GetTokenVersionAsync(Guid id, CancellationToken ct = default) => Task.FromResult(All.FirstOrDefault(u => u.Id == id)?.TokenVersion);
        public Task ConfirmEmailAsync(Guid id, DateTime at, CancellationToken ct = default)
        {
            if (All.FirstOrDefault(u => u.Id == id) is { EmailConfirmedAt: null } u) u.EmailConfirmedAt = at;
            return Task.CompletedTask;
        }
        public Task<User?> ResetPasswordAsync(Guid id, string hash, DateTime at, CancellationToken ct = default)
        {
            var u = All.FirstOrDefault(x => x.Id == id);
            if (u is not null) { u.PasswordHash = hash; u.TokenVersion++; u.EmailConfirmedAt ??= at; }
            return Task.FromResult(u);
        }
        public Task<bool> DeleteAsync(Guid id, CancellationToken ct = default) => Task.FromResult(All.RemoveAll(u => u.Id == id) > 0);
    }

    private sealed class FakeHasher : IPasswordHasher
    {
        public string Hash(string password) => "hashed:" + password;
        public bool Verify(string hash, string password) => hash == "hashed:" + password;
    }

    private sealed class FakeTokens : ITokenService
    {
        public AccessToken CreateFor(User user) => new("token-for-" + user.UserName, DateTime.UtcNow.AddDays(1));
    }

    private sealed class FakeCurrentUser(Guid? id = null) : ICurrentUser
    {
        public Guid? UserId { get; } = id;
    }

    private sealed record Setup(AuthService Auth, FakeUsers Users, InMemoryEmailCodes Codes, CapturingEmailSender Email, ManualClock Clock);

    private static Setup CreateFull(Guid? currentUserId = null, FakeUsers? users = null)
    {
        users ??= new FakeUsers();
        var codes = new InMemoryEmailCodes();
        var email = new CapturingEmailSender();
        var clock = new ManualClock();
        var auth = new AuthService(users, new FakeHasher(), new FakeTokens(), new FakeCurrentUser(currentUserId),
            new EmailCodeService(codes, email, clock), clock, NullLogger<AuthService>.Instance);
        return new(auth, users, codes, email, clock);
    }

    private static (AuthService service, FakeUsers users) Create(Guid? currentUserId = null)
    {
        var setup = CreateFull(currentUserId);
        return (setup.Auth, setup.Users);
    }

    // ─── Testler ───

    [Fact]
    public async Task Register_StoresHashNotPassword_AndReturnsToken()
    {
        var (auth, users) = Create();

        var result = await auth.RegisterAsync(new RegisterRequest(" Gulnur ", "Gulnur@Mail.com", "gizli-sifre-123"));

        Assert.NotNull(result.Response);
        Assert.Equal("token-for-Gulnur", result.Response.AccessToken);
        var saved = Assert.Single(users.All);
        Assert.Equal("Gulnur", saved.UserName);             // baştaki/sondaki boşluk silindi
        Assert.Equal("GULNUR", saved.NormalizedUserName);
        Assert.Equal("GULNUR@MAIL.COM", saved.NormalizedEmail);
        Assert.NotEqual("gizli-sifre-123", saved.PasswordHash); // şifre düz metin saklanmaz
    }

    [Fact]
    public async Task Register_SameUserNameDifferentCase_IsConflict()
    {
        var (auth, _) = Create();
        await auth.RegisterAsync(new RegisterRequest("gulnur", "a@a.com", "12345678"));

        var result = await auth.RegisterAsync(new RegisterRequest("GULNUR", "b@b.com", "12345678"));

        Assert.Null(result.Response);
        Assert.Contains("userName", result.Conflicts!.Keys);
    }

    [Fact]
    public async Task Login_WithUserNameOrEmail_Works()
    {
        var (auth, _) = Create();
        await auth.RegisterAsync(new RegisterRequest("gulnur", "gulnur@mail.com", "12345678"));

        Assert.NotNull(await auth.LoginAsync(new LoginRequest("GulNur", "12345678")));
        Assert.NotNull(await auth.LoginAsync(new LoginRequest("GULNUR@mail.com", "12345678")));
    }

    [Fact]
    public async Task Login_WrongPasswordOrUnknownUser_ReturnsNull()
    {
        var (auth, _) = Create();
        await auth.RegisterAsync(new RegisterRequest("gulnur", "gulnur@mail.com", "12345678"));

        Assert.Null(await auth.LoginAsync(new LoginRequest("gulnur", "yanlis-sifre")));
        Assert.Null(await auth.LoginAsync(new LoginRequest("olmayan", "12345678")));
    }

    [Fact]
    public async Task GetMe_WithoutLogin_ReturnsNull()
    {
        var (auth, _) = Create(currentUserId: null);

        Assert.Null(await auth.GetMeAsync());
    }

    [Fact]
    public async Task DeleteMe_WithCorrectPassword_RemovesUser()
    {
        var id = Guid.NewGuid();
        var (auth, users) = Create(currentUserId: id);
        users.All.Add(new User { Id = id, UserName = "g", NormalizedUserName = "G", Email = "g@g.com", NormalizedEmail = "G@G.COM", PasswordHash = "hashed:12345678" });

        Assert.Equal(DeleteAccountResult.Deleted, await auth.DeleteMeAsync(new DeleteAccountRequest("12345678")));
        Assert.Empty(users.All);
    }

    [Fact]
    public async Task DeleteMe_WithWrongPassword_KeepsUser()
    {
        var id = Guid.NewGuid();
        var (auth, users) = Create(currentUserId: id);
        users.All.Add(new User { Id = id, UserName = "g", NormalizedUserName = "G", Email = "g@g.com", NormalizedEmail = "G@G.COM", PasswordHash = "hashed:12345678" });

        Assert.Equal(DeleteAccountResult.WrongPassword, await auth.DeleteMeAsync(new DeleteAccountRequest("yanlis-sifre")));
        Assert.Single(users.All);
    }

    [Fact]
    public async Task DeleteMe_NotSignedIn_IsNotFound()
    {
        var (auth, _) = Create(currentUserId: null);

        Assert.Equal(DeleteAccountResult.NotFound, await auth.DeleteMeAsync(new DeleteAccountRequest("12345678")));
    }
}

public class AuthValidatorTests
{
    [Fact]
    public void ValidRegistration_HasNoErrors()
    {
        Assert.Empty(AuthValidator.Validate(new RegisterRequest("gülnur_20", "g@mail.com", "12345678")));
    }

    [Theory]
    [InlineData("ab")]             // çok kısa
    [InlineData("boşluk var")]     // boşluk
    [InlineData("tire-olmaz")]     // izin verilmeyen karakter
    public void BadUserName_IsRejected(string userName)
    {
        Assert.Contains("userName", AuthValidator.Validate(new RegisterRequest(userName, "g@mail.com", "12345678")).Keys);
    }

    [Theory]
    [InlineData("mail-yok")]
    [InlineData("a@b")]
    public void BadEmail_IsRejected(string email)
    {
        Assert.Contains("email", AuthValidator.Validate(new RegisterRequest("gulnur", email, "12345678")).Keys);
    }

    [Fact]
    public void ShortPassword_IsRejected()
    {
        Assert.Contains("password", AuthValidator.Validate(new RegisterRequest("gulnur", "g@mail.com", "1234567")).Keys);
    }
}

/// <summary>E-posta doğrulama ve şifre sıfırlama (sahte depo, e-posta ve saatle).</summary>
public partial class AuthServiceTests
{

    [Fact]
    public async Task Register_SendsVerificationCode_UserStartsUnconfirmed()
    {
        var s = CreateFull();

        var result = await s.Auth.RegisterAsync(new RegisterRequest("gulnur", "gulnur@mail.com", "gizli-sifre-123"));

        Assert.False(result.Response!.User.EmailConfirmed);
        var mail = Assert.Single(s.Email.Sent);
        Assert.Equal("gulnur@mail.com", mail.To);
        Assert.Matches(@"^\d{6}$", s.Email.LastCode);
        Assert.Contains(s.Email.LastCode, mail.TextBody);
        // Kodun kendisi saklanmıyor, sadece özeti.
        Assert.DoesNotContain(s.Email.LastCode, Assert.Single(s.Codes.All.Values).CodeHash);
    }

    [Fact]
    public async Task Register_StillSucceeds_WhenEmailCannotBeSent()
    {
        var s = CreateFull();
        s.Email.Fail = true;

        var result = await s.Auth.RegisterAsync(new RegisterRequest("gulnur", "gulnur@mail.com", "gizli-sifre-123"));

        Assert.NotNull(result.Response);
        Assert.Empty(s.Codes.All); // gönderilemeyen kod geçerli kalmaz
    }

    [Fact]
    public async Task ConfirmEmail_WithCodeFromEmail_Works()
    {
        var anonymous = CreateFull();
        await anonymous.Auth.RegisterAsync(new RegisterRequest("gulnur", "gulnur@mail.com", "eski-sifre-123"));
        var user = Assert.Single(anonymous.Users.All);
        var code = anonymous.Email.LastCode;
        // Aynı depoyu kullanan, giriş yapmış servis.
        var me = new AuthService(anonymous.Users, new FakeHasher(), new FakeTokens(), new FakeCurrentUser(user.Id),
            new EmailCodeService(anonymous.Codes, anonymous.Email, anonymous.Clock), anonymous.Clock, NullLogger<AuthService>.Instance);

        var confirmed = await me.ConfirmEmailAsync(new ConfirmEmailRequest($"{code[..3]} {code[3..]}")); // boşluklu da olur

        Assert.True(confirmed!.EmailConfirmed);
        Assert.NotNull(user.EmailConfirmedAt);
        Assert.Empty(anonymous.Codes.All);
        Assert.Equal(SendCodeStatus.AlreadyConfirmed, (await me.SendVerificationCodeAsync()).Status);
    }

    [Fact]
    public async Task Code_IsCancelled_AfterFiveWrongAttempts()
    {
        var (s, user) = await RegisteredWithSharedServices();
        var code = s.Email.LastCode;
        var wrong = code == "111111" ? "222222" : "111111";

        for (var i = 0; i < EmailCodeService.MaxFailedAttempts; i++)
            Assert.Null(await s.Me.ConfirmEmailAsync(new ConfirmEmailRequest(wrong)));

        Assert.Null(await s.Me.ConfirmEmailAsync(new ConfirmEmailRequest(code))); // doğru kod artık geçmez
        Assert.Null(user.EmailConfirmedAt);
    }

    [Fact]
    public async Task Code_Expires_After15Minutes()
    {
        var (s, user) = await RegisteredWithSharedServices();
        s.Clock.Advance(EmailCodeService.Lifetime + TimeSpan.FromSeconds(1));

        Assert.Null(await s.Me.ConfirmEmailAsync(new ConfirmEmailRequest(s.Email.LastCode)));
        Assert.Null(user.EmailConfirmedAt);
    }

    [Fact]
    public async Task Resend_IsBlockedForAMinute_ThenNewCodeReplacesOld()
    {
        var (s, _) = await RegisteredWithSharedServices();
        var first = s.Email.LastCode;

        var tooSoon = await s.Me.SendVerificationCodeAsync();
        Assert.Equal(SendCodeStatus.TooSoon, tooSoon.Status);
        Assert.InRange(tooSoon.RetryAfterSeconds, 1, 60);

        s.Clock.Advance(EmailCodeService.ResendCooldown);
        Assert.Equal(SendCodeStatus.Sent, (await s.Me.SendVerificationCodeAsync()).Status);
        Assert.Equal(2, s.Email.Sent.Count);
        if (s.Email.LastCode != first) // çok düşük ihtimalle aynı kod gelebilir
            Assert.Null(await s.Me.ConfirmEmailAsync(new ConfirmEmailRequest(first)));
    }

    [Fact]
    public async Task ResetPassword_ChangesPassword_BumpsTokenVersion_AndConfirmsEmail()
    {
        var (s, user) = await RegisteredWithSharedServices();
        s.Clock.Advance(TimeSpan.FromMinutes(5));

        await s.Anonymous.ForgotPasswordAsync(new ForgotPasswordRequest("GULNUR@mail.com"));
        var reset = await s.Anonymous.ResetPasswordAsync(new ResetPasswordRequest("gulnur", s.Email.LastCode, "yeni-sifre-456"));

        Assert.NotNull(reset);
        Assert.True(reset.User.EmailConfirmed);
        Assert.Equal(1, user.TokenVersion);
        Assert.Null(await s.Anonymous.LoginAsync(new LoginRequest("gulnur", "eski-sifre-123")));
        Assert.NotNull(await s.Anonymous.LoginAsync(new LoginRequest("gulnur", "yeni-sifre-456")));
        // Kod bir kez kullanılır.
        Assert.Null(await s.Anonymous.ResetPasswordAsync(new ResetPasswordRequest("gulnur", s.Email.LastCode, "ucuncu-sifre")));
    }

    [Fact]
    public async Task ResetPassword_VerificationCodeDoesNotWork()
    {
        var (s, user) = await RegisteredWithSharedServices();

        // Kayıtta gelen doğrulama kodu şifre sıfırlamada geçmez.
        Assert.Null(await s.Anonymous.ResetPasswordAsync(new ResetPasswordRequest("gulnur", s.Email.LastCode, "yeni-sifre-456")));
        Assert.Equal(0, user.TokenVersion);
    }

    [Fact]
    public async Task ForgotPassword_UnknownUser_SendsNothing()
    {
        var s = CreateFull();

        await s.Auth.ForgotPasswordAsync(new ForgotPasswordRequest("kimse@mail.com"));

        Assert.Empty(s.Email.Sent);
        Assert.Null(await s.Auth.ResetPasswordAsync(new ResetPasswordRequest("kimse@mail.com", "123456", "yeni-sifre-456")));
    }

    [Fact]
    public void ResetValidator_RequiresCodeAndStrongPassword()
    {
        var errors = AuthValidator.Validate(new ResetPasswordRequest("", "", "kisa"));
        Assert.Equal(["code", "login", "newPassword"], errors.Keys.Order());
    }

    private sealed record Shared(AuthService Anonymous, AuthService Me, CapturingEmailSender Email, ManualClock Clock);

    /// <summary>Aynı sahte depo, e-posta ve saati paylaşan iki servis: biri girişsiz, biri giriş yapmış.</summary>
    private static async Task<(Shared, User)> RegisteredWithSharedServices()
    {
        var anonymous = CreateFull();
        await anonymous.Auth.RegisterAsync(new RegisterRequest("gulnur", "gulnur@mail.com", "eski-sifre-123"));
        var user = Assert.Single(anonymous.Users.All);
        var me = new AuthService(anonymous.Users, new FakeHasher(), new FakeTokens(), new FakeCurrentUser(user.Id),
            new EmailCodeService(anonymous.Codes, anonymous.Email, anonymous.Clock), anonymous.Clock, NullLogger<AuthService>.Instance);
        return (new Shared(anonymous.Auth, me, anonymous.Email, anonymous.Clock), user);
    }
}
