namespace Patika.Application.Auth;

public sealed record RegisterRequest(string UserName, string Email, string Password);

/// <summary>Login: kullanıcı adı ya da e-posta.</summary>
public sealed record LoginRequest(string Login, string Password);

public sealed record UserResponse(Guid Id, string UserName, string Email, DateTime CreatedAt);

public sealed record AuthResponse(string AccessToken, DateTime ExpiresAt, UserResponse User);
