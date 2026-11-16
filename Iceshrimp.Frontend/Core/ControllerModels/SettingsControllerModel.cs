using Iceshrimp.Frontend.Core.Miscellaneous;
using Iceshrimp.Frontend.Core.Services;
using Iceshrimp.Shared.Schemas.Web;
using Microsoft.AspNetCore.Components.Forms;

namespace Iceshrimp.Frontend.Core.ControllerModels;

internal class SettingsControllerModel(ApiClient api)
{
	public Task<UserSettingsResponse> GetSettingsAsync() =>
		api.CallAsync<UserSettingsResponse>(HttpMethod.Get, "/settings");

	public Task<bool> UpdateSettingsAsync(UserSettingsRequest settings) =>
		api.CallNullableAsync(HttpMethod.Put, "/settings", data: settings);

	public Task<TwoFactorEnrollmentResponse> EnrollTwoFactorAsync() =>
		api.CallAsync<TwoFactorEnrollmentResponse>(HttpMethod.Post, "settings/2fa/enroll");

	public Task ConfirmTwoFactorAsync(TwoFactorRequest request) =>
		api.CallAsync(HttpMethod.Post, "settings/2fa/confirm", data: request);

	public Task DisableTwoFactorAsync(TwoFactorRequest request) =>
		api.CallAsync(HttpMethod.Post, "settings/2fa/disable", data: request);
	
	public Task DeleteAccountAsync(DeleteAccountRequest request) =>
		api.CallAsync(HttpMethod.Delete, "settings/delete_account", data: request);

	public Task<List<UserResponse>> GetBlockingAsync(PaginationQuery pq) =>
		api.CallAsync<List<UserResponse>>(HttpMethod.Get, "settings/blocking", pq);

	public Task<DriveFileResponse> ExportBlockingAsync() =>
		api.CallAsync<DriveFileResponse>(HttpMethod.Post, "settings/export/blocking");

	public Task<DriveFileResponse> ExportFollowingAsync() =>
		api.CallAsync<DriveFileResponse>(HttpMethod.Post, "settings/export/following");

	public Task<DriveFileResponse> ExportMutingAsync() =>
		api.CallAsync<DriveFileResponse>(HttpMethod.Post, "settings/export/muting");

	public Task ImportBlockingAsync(IBrowserFile file) =>
		api.CallAsync(HttpMethod.Post, "settings/import/blocking", data: file);

	public Task ImportFollowingAsync(IBrowserFile file) =>
		api.CallAsync(HttpMethod.Post, "settings/import/following", data: file);

	public Task ImportMutingAsync(IBrowserFile file) =>
		api.CallAsync(HttpMethod.Post, "settings/import/muting", data: file);
}