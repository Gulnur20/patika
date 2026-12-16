namespace Patika.Application.Auth;

public sealed record RegisterRequest(string UserName, string Email, string Password);

/// <summary>Login: kullanıcı adı ya da e-posta.</summary>
public sealed record LoginRequest(string Login, string Password);

/// <summary>Hesap silme: yanlışlıkla ya da telefonu eline alan başkası silemesin diye şifre tekrar sorulur.</summary>
public sealed record DeleteAccountRequest(string Password);

public sealed record UserResponse(Guid Id, string UserName, string Email, DateTime CreatedAt);

public sealed record AuthResponse(string AccessToken, DateTime ExpiresAt, UserResponse User);
