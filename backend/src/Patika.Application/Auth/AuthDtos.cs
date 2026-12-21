namespace Patika.Application.Auth;

public sealed record RegisterRequest(string UserName, string Email, string Password);

/// <summary>Login: kullanıcı adı ya da e-posta.</summary>
public sealed record LoginRequest(string Login, string Password);

/// <summary>Hesap silme: yanlışlıkla ya da telefonu eline alan başkası silemesin diye şifre tekrar sorulur.</summary>
public sealed record DeleteAccountRequest(string Password);

public sealed record UserResponse(Guid Id, string UserName, string Email, bool EmailConfirmed, DateTime CreatedAt);

public sealed record AuthResponse(string AccessToken, DateTime ExpiresAt, UserResponse User);

/// <summary>Şifremi unuttum: kullanıcı adı ya da e-posta. Kayıtlı olsun olmasın cevap aynı.</summary>
public sealed record ForgotPasswordRequest(string Login);

/// <summary>E-postaya gelen kod ve yeni şifre.</summary>
public sealed record ResetPasswordRequest(string Login, string Code, string NewPassword);

/// <summary>E-posta doğrulama kodu.</summary>
public sealed record ConfirmEmailRequest(string Code);
