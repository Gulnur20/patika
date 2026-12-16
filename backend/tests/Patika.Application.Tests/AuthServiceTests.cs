using Patika.Application.Abstractions;
using Patika.Application.Auth;
using Patika.Domain.Entities;

namespace Patika.Application.Tests;

public class AuthServiceTests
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
        public Task<bool> ExistsAsync(Guid id, CancellationToken ct = default) => Task.FromResult(All.Any(u => u.Id == id));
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

    private static (AuthService service, FakeUsers users) Create(Guid? currentUserId = null)
    {
        var users = new FakeUsers();
        return (new AuthService(users, new FakeHasher(), new FakeTokens(), new FakeCurrentUser(currentUserId)), users);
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
