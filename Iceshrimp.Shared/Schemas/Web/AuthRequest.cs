namespace Iceshrimp.Shared.Schemas.Web;

public class AuthRequest
{
	public required string Username { get; set; }
	public required string Password { get; set; }
}

public class RegistrationRequest : AuthRequest
{
	/// <summary>
	/// Invite code
	/// </summary>
	public string? Invite { get; set; }
}

public class ChangePasswordRequest
{
	public required string OldPassword { get; set; }
	public required string NewPassword { get; set; }
}

public class ResetPasswordRequest
{
	public required string Password { get; set; }
}

public class TwoFactorRequest
{
	/// <summary>
	/// Two-factor authentication code from the associated authenticator
	/// </summary>
	public required string Code { get; set; }
}

public class DeleteAccountRequest
{
	
	public required string  Password      { get; set; }
	public          string? TwoFactorCode { get; set; }
}