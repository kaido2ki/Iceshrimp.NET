using Iceshrimp.Backend.Controllers.Mastodon.Schemas.Entities;
using Iceshrimp.Backend.Controllers.Pleroma.Schemas.Entities;
using Iceshrimp.Backend.Core.Configuration;
using Iceshrimp.Backend.Core.Database;
using Iceshrimp.Backend.Core.Database.Tables;
using Iceshrimp.Backend.Core.Extensions;
using Iceshrimp.Backend.Core.Helpers.LibMfm.Conversion;
using Iceshrimp.Backend.Core.Services;
using Iceshrimp.Utils.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Enums = Iceshrimp.Backend.Core.Configuration.Enums;

namespace Iceshrimp.Backend.Controllers.Mastodon.Renderers;

public class UserRenderer(
	IOptions<Config.InstanceSection> config,
	IOptionsSnapshot<Config.SecuritySection> security,
	MfmConverter mfmConverter,
	DatabaseContext db,
	FlagService flags
) : IScopedService
{
	private readonly string _transparent = $"https://{config.Value.WebDomain}/assets/transparent.png";

	public Task<AccountEntity> RenderAsync(User user, UserProfile? profile, User? localUser, bool source = false, bool withFormattedFields = false)
		=> RenderAsync(user, profile, localUser, null, source, withFormattedFields);

	private async Task<AccountEntity> RenderAsync(
		User user, UserProfile? profile, User? localUser, UserRendererDto? data = null, bool source = false, bool withFormattedFields = false
	)
	{
		var acct = user.Username;
		if (user.IsRemoteUser)
			acct += $"@{user.Host}";

		var profileEmoji = data?.Emoji.Where(p => user.Emojis.Contains(p.Id)).ToList() ?? await GetEmojiAsync([user]);
		var mentions     = profile?.Mentions ?? [];
		var fields = profile?.Fields
		                    .Select(p => new Field
		                    {
			                    Name  = p.Name,
			                    Value = (mfmConverter.ToHtml(p.Value, mentions, user.Host)).Html,
			                    VerifiedAt = p.IsVerified.HasValue && p.IsVerified.Value
				                    ? DateTime.Now.ToStringIso8601Like()
				                    : null
		                    })
		                    .ToList() ?? [];

		var canBite = (data?.CanBite ?? await GetCanBiteAsync([user], localUser)).Contains(user.Id);

		var fieldsSource = source
			? profile?.Fields.Select(p => new Field { Name = p.Name, Value = p.Value }).ToList() ?? []
			: [];

		var avatarAlt = data?.AvatarAlt.GetValueOrDefault(user.Id);
		var bannerAlt = data?.BannerAlt.GetValueOrDefault(user.Id);
		
		string? favicon;
		string? softwareName;
		string? softwareVersion;
		if (user.IsRemoteUser)
		{
			var instInfo   = data?.Instance.Where(p => p.Host == user.Host).ToList();
			favicon         = instInfo!.Select(p => p.GetFaviconAccessUrl(config.Value)).FirstOrDefault() ?? "";
			softwareName    = instInfo!.Select(p => p.SoftwareName).FirstOrDefault() ?? "";
			softwareVersion = instInfo!.Select(p => p.SoftwareVersion).FirstOrDefault() ?? "";
		}
		else
		{
			favicon         = $"https://{config.Value.WebDomain}/_content/Iceshrimp.Assets.Branding/favicon.png";
			softwareName    = "iceshrimp";
			softwareVersion = config.Value.Version;
		}
		
		var res = new AccountEntity
		{
			Id                 = user.Id,
			DisplayName        = user.DisplayName ?? user.Username,
			AvatarUrl          = user.GetAvatarUrl(config.Value),
			Username           = user.Username,
			Acct               = acct,
			FullyQualifiedName = $"{user.Username}@{user.Host ?? config.Value.AccountDomain}",
			IsLocked           = user.IsLocked,
			CreatedAt          = user.CreatedAt.ToStringIso8601Like(),
			LastStatusAt       = user.LastNoteAt?.ToStringIso8601Like(),
			FollowersCount     = user.FollowersCount,
			FollowingCount     = user.FollowingCount,
			StatusesCount      = user.NotesCount,
			Note               = withFormattedFields 
				? profile?.Description ?? "" 
				: mfmConverter.ToHtml(profile?.Description ?? "", mentions, user.Host).Html,
			FormattedNote      = withFormattedFields 
				? mfmConverter.ToHtml(profile?.Description ?? "", mentions, user.Host).Html
				: null,
			Url                = profile?.Url ?? user.Uri ?? user.GetPublicUrl(config.Value),
			Uri                = user.Uri ?? user.GetPublicUri(config.Value),
			AvatarStaticUrl    = user.GetAvatarUrl(config.Value), //TODO
			AvatarDescription  = avatarAlt ?? "",
			HeaderUrl          = user.GetBannerUrl(config.Value) ?? _transparent,
			HeaderStaticUrl    = user.GetBannerUrl(config.Value) ?? _transparent, //TODO
			HeaderDescription  = bannerAlt ?? "",
			MovedToAccount     = null, //TODO
			IsBot              = user.IsBot,
			IsDiscoverable     = user.IsExplorable,
			Fields             = withFormattedFields 
				? fieldsSource
				: fields,
			FormattedFields    = withFormattedFields
				? fields
				: null,
			Emoji              = profileEmoji,
			AttributionDomains = user.AttributionDomains ?? [],
			Pleroma            = flags.IsPleroma.Value
				? new PleromaUserExtensions
				{
					Favicon     = favicon
				} : null,
			Akkoma             = flags.IsPleroma.Value
				? new AkkomaUserExtensions
				{
					Instance = new AkkomaInstanceEntity
					{
						Name = user.Host ?? config.Value.AccountDomain,
						NodeInfo = new AkkomaNodeInfoEntity
						{
							Software = new AkkomaNodeInfoSoftwareEntity
							{
								Name    = softwareName,
								Version = softwareVersion
							}
						}
					},
					PermitFollowback = user.UserSettings?.AutoAcceptFollowed
				} : null,
			BiteControls = user.CanBite switch
			{
				User.BiteControl.Public    => BiteControl.Public,
				User.BiteControl.Followers => BiteControl.Followers,
				_                          => BiteControl.None,
			},
			CanBite = canBite,
			Role = user == localUser
				? user.IsAdmin
					? AccountRole.Admin()
					: user.IsModerator
						? AccountRole.Moderator()
						: new AccountRole()
				: null,
			State = user == localUser
				? new AccountState
				{
					//FIXME: this is a stub until we have account approvals/emails implemented
					Functional = true,
					Confirmed  = true,
					Approved   = true,
					Error      = null,
					ErrorCode  = null
				}
				: null
		};

		if (localUser is null && security.Value.PublicPreview == Enums.PublicPreview.RestrictedNoMedia) //TODO
		{
			res.AvatarUrl       = user.GetIdenticonUrl(config.Value);
			res.AvatarStaticUrl = user.GetIdenticonUrl(config.Value);
			res.HeaderUrl       = _transparent;
			res.HeaderStaticUrl = _transparent;
		}

		if (source)
		{
			res.Source = new AccountSource
			{
				Fields   = fieldsSource,
				AttributionDomains = user.AttributionDomains ?? [],
				Language = "",
				Note     = profile?.Description ?? "",
				Privacy =
					StatusEntity.EncodeVisibility(user.UserSettings?.DefaultNoteVisibility
					                              ?? Note.NoteVisibility.Public),
				Sensitive          = false,
				FollowRequestCount = await db.FollowRequests.CountAsync(p => p.Followee == user)
			};
		}

		return res;
	}

	private async Task<List<EmojiEntity>> GetEmojiAsync(IEnumerable<User> users)
	{
		var ids = users.SelectMany(p => p.Emojis).ToList();
		if (ids.Count == 0) return [];

		return await db.Emojis
		               .Where(p => ids.Contains(p.Id))
		               .Select(p => new EmojiEntity
		               {
			               Id              = p.Id,
			               Shortcode       = p.Name,
			               Url             = p.GetAccessUrl(config.Value),
			               StaticUrl       = p.GetAccessUrl(config.Value), //TODO
			               VisibleInPicker = true,
			               Category        = p.Category
		               })
		               .ToListAsync();
	}

	private async Task<Dictionary<string, string?>> GetAvatarAltAsync(IEnumerable<User> users)
	{
		var ids = users.Select(p => p.Id).ToList();
		return await db.Users
		               .Where(p => ids.Contains(p.Id))
		               .Include(p => p.Avatar)
		               .ToDictionaryAsync(p => p.Id, p => p.Avatar?.Comment);
	}

	private async Task<Dictionary<string, string?>> GetBannerAltAsync(IEnumerable<User> users)
	{
		var ids = users.Select(p => p.Id).ToList();
		return await db.Users
		               .Where(p => ids.Contains(p.Id))
		               .Include(p => p.Banner)
		               .ToDictionaryAsync(p => p.Id, p => p.Banner?.Comment);
	}
	
	private async Task<List<Instance>> GetInstanceAsync(IEnumerable<User> users)
	{
		var hosts = users.Select(p => p.Host).ToList();
		
		return await db.Instances
		               .Where(p => hosts.Contains(p.Host))
		               .ToListAsync();
	}

	private async Task<List<string>> GetCanBiteAsync(IEnumerable<User> users, User? localUser)
	{
		if (localUser == null) return [];

		var ids = users.Where(p => p != localUser).Select(p => p.Id).Distinct().ToList();
		if (ids.Count == 0) return [];

		return await db.Users
		               .Where(p => ids.Contains(p.Id) && (p.CanBite == User.BiteControl.Public
		                                                  || (p.CanBite == User.BiteControl.Followers
		                                                      && p.Followers.Contains(localUser))))
		               .Select(p => p.Id)
		               .ToListAsync();
	}

	public async Task<AccountEntity> RenderAsync(User user, User? localUser)
	{
		var data = new UserRendererDto
		{
			Emoji     = await GetEmojiAsync([user]),
			AvatarAlt = await GetAvatarAltAsync([user]),
			BannerAlt = await GetBannerAltAsync([user]),
			Instance  = await GetInstanceAsync([user]),
			CanBite   = await GetCanBiteAsync([user], localUser)
		};

		return await RenderAsync(user, user.UserProfile, localUser, data);
	}

	public async Task<IEnumerable<AccountEntity>> RenderManyAsync(IEnumerable<User> users, User? localUser)
	{
		var userList = users.ToList();
		if (userList.Count == 0) return [];

		var data = new UserRendererDto
		{
			Emoji     = await GetEmojiAsync(userList),
			AvatarAlt = await GetAvatarAltAsync(userList),
			BannerAlt = await GetBannerAltAsync(userList),
			Instance  = await GetInstanceAsync(userList),
			CanBite   = await GetCanBiteAsync(userList, localUser)
		};

		return await userList.Select(p => RenderAsync(p, p.UserProfile, localUser, data)).AwaitAllAsync();
	}

	private class UserRendererDto
	{
		public required List<EmojiEntity>           Emoji;
		public required Dictionary<string, string?> AvatarAlt;
		public required Dictionary<string, string?> BannerAlt;
		public required List<Instance>              Instance;
		public required List<string>                CanBite;
	}
}
