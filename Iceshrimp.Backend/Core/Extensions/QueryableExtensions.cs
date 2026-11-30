using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using EntityFrameworkCore.Projectables;
using Iceshrimp.Backend.Controllers.Mastodon.Renderers;
using Iceshrimp.Backend.Controllers.Mastodon.Schemas;
using Iceshrimp.Backend.Controllers.Mastodon.Schemas.Entities;
using Iceshrimp.Backend.Controllers.Shared.Attributes;
using Iceshrimp.Backend.Controllers.Shared.Schemas;
using Iceshrimp.Backend.Core.Database;
using Iceshrimp.Backend.Core.Database.Tables;
using Iceshrimp.Backend.Core.Middleware;
using Iceshrimp.EntityFrameworkCore.Extensions;
using Iceshrimp.Shared.Helpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Iceshrimp.Backend.Core.Extensions;

public static class QueryableExtensions
{
	extension<T>(IQueryable<T> query) where T : IIdentifiable
	{
		public IQueryable<T> Paginate(
			MastodonPaginationQuery pq,
			int defaultLimit,
			int maxLimit
		)
		{
			if (pq.Limit is < 1)
				throw GracefulException.BadRequest("Limit cannot be less than 1");

			if (pq is { SinceId: not null, MinId: not null })
				throw GracefulException.BadRequest("Can't use sinceId and minId params simultaneously");

			// @formatter:off
			query = pq switch
			{
				{ SinceId: not null, MaxId: not null } => query.Where(p => p.Id.IsGreaterThan(pq.SinceId) && p.Id.IsLessThan(pq.MaxId))
				                                               .OrderByDescending(p => p.Id),
				{ MinId: not null, MaxId: not null }   => query.Where(p => p.Id.IsGreaterThan(pq.MinId) && p.Id.IsLessThan(pq.MaxId))
				                                               .OrderBy(p => p.Id),
				{ SinceId: not null }                  => query.Where(p => p.Id.IsGreaterThan(pq.SinceId))
				                                               .OrderByDescending(p => p.Id),
				{ MinId: not null }                    => query.Where(p => p.Id.IsGreaterThan(pq.MinId))
				                                               .OrderBy(p => p.Id),
				{ MaxId: not null }                    => query.Where(p => p.Id.IsLessThan(pq.MaxId))
				                                               .OrderByDescending(p => p.Id),
				_                                      => query.OrderByDescending(p => p.Id)
			};
			// @formatter:on

			return query.Skip(pq.Offset ?? 0).Take(Math.Min(pq.Limit ?? defaultLimit, maxLimit));
		}

		public IQueryable<T> Paginate(
			Expression<Func<T, string>> predicate,
			MastodonPaginationQuery pq,
			int defaultLimit,
			int maxLimit
		)
		{
			if (pq.Limit is < 1)
				throw GracefulException.BadRequest("Limit cannot be less than 1");

			if (pq is { SinceId: not null, MinId: not null })
				throw GracefulException.BadRequest("Can't use sinceId and minId params simultaneously");

			// @formatter:off
			query = pq switch
			{
				{ SinceId: not null, MaxId: not null } => query.Where(predicate.Compose(id => id.IsGreaterThan(pq.SinceId) && id.IsLessThan(pq.MaxId)))
				                                               .OrderByDescending(predicate),
				{ MinId: not null, MaxId: not null }   => query.Where(predicate.Compose(id => id.IsGreaterThan(pq.MinId) && id.IsLessThan(pq.MaxId)))
				                                               .OrderBy(predicate),
				{ SinceId: not null }                  => query.Where(predicate.Compose(id => id.IsGreaterThan(pq.SinceId)))
				                                               .OrderByDescending(predicate),
				{ MinId: not null }                    => query.Where(predicate.Compose(id => id.IsGreaterThan(pq.MinId)))
				                                               .OrderBy(predicate),
				{ MaxId: not null }                    => query.Where(predicate.Compose(id => id.IsLessThan(pq.MaxId)))
				                                               .OrderByDescending(predicate),
				_                                      => query.OrderByDescending(predicate)
			};
			// @formatter:on

			return query.Skip(pq.Offset ?? 0).Take(Math.Min(pq.Limit ?? defaultLimit, maxLimit));
		}

		public IQueryable<T> Paginate(
			Expression<Func<T, long>> predicate,
			MastodonPaginationQuery pq,
			int defaultLimit,
			int maxLimit
		)
		{
			if (pq.Limit is < 1)
				throw GracefulException.BadRequest("Limit cannot be less than 1");

			if (pq is { SinceId: not null, MinId: not null })
				throw GracefulException.BadRequest("Can't use sinceId and minId params simultaneously");

			long? sinceId = null;
			long? minId   = null;
			long? maxId   = null;

			if (pq.SinceId != null)
			{
				if (!long.TryParse(pq.SinceId, out var res))
					throw GracefulException.BadRequest("sinceId must be an integer");
				sinceId = res;
			}

			if (pq.MinId != null)
			{
				if (!long.TryParse(pq.MinId, out var res))
					throw GracefulException.BadRequest("minId must be an integer");
				minId = res;
			}

			if (pq.MaxId != null)
			{
				if (!long.TryParse(pq.MaxId, out var res))
					throw GracefulException.BadRequest("maxId must be an integer");
				maxId = res;
			}

			// @formatter:off
			query = pq switch
			{
				{ SinceId: not null, MaxId: not null } => query.Where(predicate.Compose(id => id > sinceId && id < maxId))
				                                               .OrderByDescending(predicate),
				{ MinId: not null, MaxId: not null }   => query.Where(predicate.Compose(id => id > minId && id < maxId))
				                                               .OrderBy(predicate),
				{ SinceId: not null }                  => query.Where(predicate.Compose(id => id > sinceId))
				                                               .OrderByDescending(predicate),
				{ MinId: not null }                    => query.Where(predicate.Compose(id => id > minId))
				                                               .OrderBy(predicate),
				{ MaxId: not null }                    => query.Where(predicate.Compose(id => id < maxId))
				                                               .OrderByDescending(predicate),
				_                                      => query.OrderByDescending(predicate)
			};
			// @formatter:on

			return query.Skip(pq.Offset ?? 0).Take(Math.Min(pq.Limit ?? defaultLimit, maxLimit));
		}

		public IQueryable<T> Paginate(
			PaginationQuery pq,
			int defaultLimit,
			int maxLimit
		)
		{
			if (pq.Limit is < 1)
				throw GracefulException.BadRequest("Limit cannot be less than 1");

			// @formatter:off
			query = pq switch
			{
				{ MinId: not null, MaxId: not null } => query.Where(p => p.Id.IsGreaterThan(pq.MinId) && p.Id.IsLessThan(pq.MaxId))
				                                             .OrderBy(p => p.Id),
				{ MinId: not null }                  => query.Where(p => p.Id.IsGreaterThan(pq.MinId))
				                                             .OrderBy(p => p.Id),
				{ MaxId: not null }                  => query.Where(p => p.Id.IsLessThan(pq.MaxId))
				                                             .OrderByDescending(p => p.Id),
				_                                    => query.OrderByDescending(p => p.Id)
			};
			// @formatter:on

			return query.Take(Math.Min(pq.Limit ?? defaultLimit, maxLimit));
		}

		public IQueryable<T> Paginate(
			MastodonPaginationQuery pq,
			ControllerContext context
		)
		{
			var attr = context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<IPaginationAttribute>();
			if (attr == null)
				throw new Exception("Route doesn't have a IPaginationAttribute");

			return Paginate(query, pq, attr.DefaultLimit, attr.MaxLimit);
		}

		public IQueryable<T> PaginateByOffset(
			MastodonPaginationQuery pq,
			int defaultLimit,
			int maxLimit
		)
		{
			if (pq.Limit is < 1)
				throw GracefulException.BadRequest("Limit cannot be less than 1");

			return query.Skip(pq.Offset ?? 0).Take(Math.Min(pq.Limit ?? defaultLimit, maxLimit));
		}

		public IQueryable<T> PaginateByOffset(
			MastodonPaginationQuery pq,
			ControllerContext context
		)
		{
			var attr = context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<IPaginationAttribute>();
			if (attr == null)
				throw new Exception("Route doesn't have a IPaginationAttribute");

			return PaginateByOffset(query, pq, attr.DefaultLimit, attr.MaxLimit);
		}

		public IQueryable<T> Paginate(
			Expression<Func<T, string>> predicate,
			MastodonPaginationQuery pq,
			ControllerContext context
		)
		{
			var attr = context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<IPaginationAttribute>();
			if (attr == null)
				throw new Exception("Route doesn't have a IPaginationAttribute");

			return Paginate(query, predicate, pq, attr.DefaultLimit, attr.MaxLimit);
		}

		public IQueryable<T> Paginate(
			Expression<Func<T, long>> predicate,
			MastodonPaginationQuery pq,
			ControllerContext context
		)
		{
			var attr = context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<IPaginationAttribute>();
			if (attr == null)
				throw new Exception("Route doesn't have a IPaginationAttribute");

			return Paginate(query, predicate, pq, attr.DefaultLimit, attr.MaxLimit);
		}

		public IQueryable<T> Paginate(
			PaginationQuery pq,
			ControllerContext context
		)
		{
			var attr = context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<IPaginationAttribute>();
			if (attr == null)
				throw new Exception("Route doesn't have a IPaginationAttribute");

			return Paginate(query, pq, attr.DefaultLimit, attr.MaxLimit);
		}

		public IQueryable<EntityWrapper<TResult>> Wrap<TResult>(
			Expression<Func<T, TResult>> predicate
		)
		{
			return query.Select(p => new EntityWrapper<TResult> { Id = p.Id, Entity = predicate.Compile().Invoke(p) });
		}
	}

	extension(IQueryable<Note> query)
	{
		public IQueryable<Note> HasVisibility(Note.NoteVisibility visibility)
		{
			return query.Where(note => note.Visibility == visibility);
		}

		public IQueryable<Note> IncludeUnpublished() => query.IgnoreQueryFilters(["Unpublished"]);

		public IQueryable<Note> FilterByUser(User user)
		{
			return query.Where(note => note.User == user);
		}

		public IQueryable<Note> FilterByUser(string? userId)
		{
			return userId != null ? query.Where(note => note.UserId == userId) : query;
		}

		public IQueryable<Note> EnsureVisibleFor(User? user)
		{
			return user == null
				? query.Where(note => note.VisibilityIsPublicOrHome && !note.LocalOnly && note.ScheduledAt == null)
				: query.Where(note => note.IsVisibleFor(user));
		}
	}

	public static IQueryable<TSource> EnsureNoteVisibilityFor<TSource>(
		this IQueryable<TSource> query, Expression<Func<TSource, Note?>> predicate, User? user
	)
	{
		return query.Where(user == null
			                   ? predicate.Compose(p => p == null || (p.VisibilityIsPublicOrHome && !p.LocalOnly))
			                   : predicate.Compose(p => p == null || p.IsVisibleFor(user)));
	}

	extension(IQueryable<Note> query)
	{
		public IQueryable<Note> PrecomputeVisibilities(User? user)
		{
			return query.Select(p => p.WithPrecomputedVisibilities(p.Reply != null && p.Reply.IsVisibleFor(user),
			                                                       p.Renote != null && p.Renote.IsVisibleFor(user),
			                                                       p.Renote != null &&
			                                                       p.Renote.Renote != null &&
			                                                       p.Renote.Renote.IsVisibleFor(user)));
		}

		public IQueryable<Note> PrecomputeNoteContextVisibilities(User? user)
		{
			return query.Select(p => p.WithPrecomputedVisibilities(p.Reply != null && p.Reply.IsVisibleFor(user),
			                                                       p.Renote != null && p.Renote.IsVisibleFor(user),
			                                                       p.Renote != null &&
			                                                       false));
		}
	}

	public static IQueryable<Notification> PrecomputeNoteVisibilities(this IQueryable<Notification> query, User user)
	{
		return query.Select(p => p.WithPrecomputedNoteVisibilities(p.Note != null &&
		                                                           p.Note.Reply != null &&
		                                                           p.Note.Reply.IsVisibleFor(user),
		                                                           p.Note != null &&
		                                                           p.Note.Renote != null &&
		                                                           p.Note.Renote.IsVisibleFor(user),
		                                                           p.Note != null &&
		                                                           p.Note.Renote != null &&
		                                                           p.Note.Renote.Renote != null &&
		                                                           p.Note.Renote.Renote.IsVisibleFor(user)));
	}

	public static IQueryable<User> PrecomputeRelationshipData(this IQueryable<User> query, User user, DatabaseContext db)
	{
		// TODO: make the memo query more efficient, see discussion:
		// https://iceshrimp.dev/iceshrimp/Iceshrimp.NET/pulls/259#issuecomment-7560
		var id = query.Select(p => p.Id);
		var memo = db.UserMemos
		             .Where(m => m.ByUserId == user.Id && id.Contains(m.TargetUserId));
		// note to anyone reading messing with this in the future:
		// the memo.FirstOrDefault is inside this Select so it's not run synchronously - please keep it in there!
		return query.Select(p => p.WithPrecomputedMemo(memo
		                                               .Where(m => m.TargetUserId == p.Id)
		                                               .Select(m => m.Text)
		                                               .FirstOrDefault() ?? "")
		                          .WithPrecomputedBlockStatus(p.IsBlocking(user), p.IsBlockedBy(user))
		                          .WithPrecomputedMuteStatus(p.IsMuting(user), p.IsMutedBy(user))
		                          .WithPrecomputedFollowStatus(p.IsFollowing(user), p.IsFollowedBy(user),
		                                                       p.IsRequested(user), p.IsRequestedBy(user))
		                          .WithPrecomputedMutedRenotes(p.MutedRenotes(user)));
	}

	public static IQueryable<Notification> FilterHiddenNotifications(
		this IQueryable<Notification> query, User user, DatabaseContext db
	)
	{
		var blocks = db.Blockings.Where(i => i.Blocker == user).Select(p => p.BlockeeId);
		var mutes  = db.Mutings.Where(i => i.Muter == user).Select(p => p.MuteeId);
		var hidden = blocks.Concat(mutes);

		return query.Where(p => !hidden.Contains(p.NotifierId) && (p.Note == null || !hidden.Contains(p.Note.Id)));
	}

	extension(IQueryable<Note> query)
	{
		public IQueryable<Note> FilterHiddenConversations(User user, DatabaseContext db)
		{
			//TODO: handle muted instances

			var blocks = db.Blockings.Where(i => i.Blocker == user).Select(p => p.BlockeeId);
			var mutes  = db.Mutings.Where(i => i.Muter == user).Select(p => p.MuteeId);
			var hidden = blocks.Concat(mutes);

			return query.Where(p => p.VisibleUserIds.IsDisjoint(hidden));
		}

		public IQueryable<Note> FilterMutedThreads(User user, DatabaseContext db)
		{
			return query.Where(p => p.User == user ||
			                        !db.NoteThreadMutings.Any(m => m.User == user && m.ThreadId == p.ThreadId));
		}

		public IQueryable<Note> FilterMutedRenotes(User user)
		{
			return query.Where(p => !p.IsPureRenote || !p.User.MutedRenotes(user));
		}
	}

	public static IQueryable<Notification> FilterMutedThreads(
		this IQueryable<Notification> query, User user, DatabaseContext db
	)
	{
		return query.Where(p => p.Note == null ||
		                        !db.NoteThreadMutings.Any(m => m.User == user && m.ThreadId == p.Note.ThreadId));
	}

	private static (IQueryable<string> hidden, IQueryable<string>? mentionsHidden) FilterHiddenInternal(
		User? user,
		DatabaseContext db,
		bool filterOutgoingBlocks = true, bool filterMutes = true,
		bool filterHiddenListMembers = false,
		string? except = null
	)
	{
		//TODO: handle muted instances

		var                 hidden         = db.Blockings.Where(p => p.Blockee == user).Select(p => p.BlockerId);
		IQueryable<string>? mentionsHidden = null;

		if (filterOutgoingBlocks)
		{
			var blockOut = db.Blockings.Where(p => p.Blocker == user).Select(p => p.BlockeeId);
			hidden         = hidden.Concat(blockOut);
			mentionsHidden = mentionsHidden == null ? blockOut : mentionsHidden.Concat(blockOut);
		}

		if (filterMutes)
		{
			var mute = db.Mutings.Where(p => p.Muter == user).Select(p => p.MuteeId);
			hidden         = hidden.Concat(mute);
			mentionsHidden = mentionsHidden == null ? mute : mentionsHidden.Concat(mute);
		}

		if (filterHiddenListMembers)
		{
			var list = db.UserListMembers.Where(p => p.UserList.User == user && p.UserList.HideFromHomeTl)
			             .Select(p => p.UserId);
			hidden         = hidden.Concat(list);
			mentionsHidden = mentionsHidden == null ? list : mentionsHidden.Concat(list);
		}

		if (except != null)
		{
			hidden         = hidden.Where(p => p != except);
			mentionsHidden = mentionsHidden?.Where(p => p != except);
		}

		return (hidden, mentionsHidden);
	}

	private static Expression<Func<Note, bool>> FilterHiddenExpr(
		IQueryable<string> hidden, IQueryable<string>? mentionsHidden, bool filterMentions
	)
	{
		if (filterMentions && mentionsHidden != null)
		{
			return note => !hidden.Contains(note.UserId) &&
			               !hidden.Contains(note.RenoteUserId) &&
			               !hidden.Contains(note.ReplyUserId) &&
			               note.Mentions.IsDisjoint(mentionsHidden) &&
			               (note.Renote == null || !hidden.Contains(note.Renote.RenoteUserId)) &&
			               (note.Renote == null || note.Renote.Mentions.IsDisjoint(mentionsHidden));
		}

		return note => !hidden.Contains(note.UserId) &&
		               !hidden.Contains(note.RenoteUserId) &&
		               !hidden.Contains(note.ReplyUserId) &&
		               (note.Renote == null || !hidden.Contains(note.Renote.RenoteUserId));
	}

	public static IQueryable<TSource> FilterHidden<TSource>(
		this IQueryable<TSource> query, Expression<Func<TSource, Note>> pred, User? user,
		DatabaseContext db,
		bool filterOutgoingBlocks = true, bool filterMutes = true,
		bool filterHiddenListMembers = false, bool filterMentions = true,
		string? except = null
	)
	{
		if (user == null)
			return query;

		var (hidden, mentionsHidden) = FilterHiddenInternal(user, db, filterOutgoingBlocks, filterMutes,
		                                                    filterHiddenListMembers, except);

		return query.Where(pred.Compose(FilterHiddenExpr(hidden, mentionsHidden, filterMentions)));
	}

	public static IQueryable<Note> FilterHidden(
		this IQueryable<Note> query, User? user, DatabaseContext db,
		bool filterOutgoingBlocks = true, bool filterMutes = true,
		bool filterHiddenListMembers = false, bool filterMentions = true,
		string? except = null
	)
	{
		if (user == null)
			return query;

		var (hidden, mentionsHidden) = FilterHiddenInternal(user, db, filterOutgoingBlocks, filterMutes,
		                                                    filterHiddenListMembers, except);

		return query.Where(FilterHiddenExpr(hidden, mentionsHidden, filterMentions));
	}

	[Projectable]
	[SuppressMessage("ReSharper", "MemberCanBePrivate.Global")]
	[SuppressMessage("ReSharper", "ParameterTypeCanBeEnumerable.Global")]
	public static bool IsDisjoint<T>(this List<T> x, IQueryable<T> y) => x.All(item => !y.Contains(item));

	public static Note EnforceRenoteReplyVisibility(this Note note)
	{
		if (!(note.PrecomputedIsReplyVisible ?? false))
			note.Reply = null;
		if (!(note.PrecomputedIsRenoteVisible ?? false))
			note.Renote = null;
		if (note.Renote?.Renote != null && !(note.Renote.PrecomputedIsRenoteVisible ?? false))
			note.Renote.Renote = null;

		return note;
	}

	public static IEnumerable<Note> EnforceRenoteReplyVisibility(this IEnumerable<Note> list)
	{
		return list.Select(EnforceRenoteReplyVisibility);
	}

	public static T EnforceRenoteReplyVisibility<T>(this T source, Expression<Func<T, Note?>> predicate)
	{
		var note = predicate.Compile().Invoke(source);
		if (note == null) return source;
		if (!(note.PrecomputedIsReplyVisible ?? false))
			note.Reply = null;
		if (!(note.PrecomputedIsRenoteVisible ?? false))
			note.Renote = null;
		if (note.Renote?.Renote != null && !(note.Renote.PrecomputedIsRenoteVisible ?? false))
			note.Renote.Renote = null;

		return source;
	}

	public static IEnumerable<T> EnforceRenoteReplyVisibility<T>(
		this IEnumerable<T> list, Expression<Func<T, Note?>> predicate
	)
	{
		return list.Select(p => EnforceRenoteReplyVisibility(p, predicate));
	}

	public static async Task<List<StatusEntity>> RenderAllForMastodonAsync(
		this IQueryable<Note> notes, NoteRenderer renderer, User? user, Filter.FilterContext? filterContext = null
	)
	{
		var list = (await notes.ToListAsync())
		           .EnforceRenoteReplyVisibility()
		           .ToList();
		return (await renderer.RenderManyAsync(list, user, filterContext)).ToList();
	}
    
    public static async Task<List<ScheduledStatusEntity>> RenderAllScheduledForMastodonAsync(
        this IQueryable<Note> notes, NoteRenderer renderer, User? user
    )
    {
        var list = await notes.ToListAsync();
        return (await renderer.RenderManyScheduledAsync(list, user)).ToList();
    }

	public static async Task<List<AccountEntity>> RenderAllForMastodonAsync(
		this IQueryable<User> users, UserRenderer renderer, User? localUser
	)
	{
		var list = await users.ToListAsync();
		return (await renderer.RenderManyAsync(list, localUser)).ToList();
	}

	public static async Task<List<NotificationEntity>> RenderAllForMastodonAsync(
		this IQueryable<Notification> notifications, NotificationRenderer renderer, User user, bool isPleroma
	)
	{
		var list = (await notifications.ToListAsync())
		           .EnforceRenoteReplyVisibility(p => p.Note)
		           .ToList();
		return (await renderer.RenderManyAsync(list, user, isPleroma)).ToList();
	}

	public static IQueryable<Note> FilterByAccountStatusesRequest(
		this IQueryable<Note> query, AccountSchemas.AccountStatusesRequest request
	)
	{
		if (request.ExcludeReplies)
			query = query.Where(p => (p.Reply == null && p.ReplyUri == null) || p.ReplyUserId == p.UserId);
		if (request.ExcludeRenotes)
			query = query.Where(p => p.Renote == null && p.RenoteUri == null);
		if (request.ExcludeDirect)
			query = query.Where(p => p.Visibility != Note.NoteVisibility.Specified);
		if (request.Tagged != null)
			query = query.Where(p => p.Tags.Contains(request.Tagged.ToLowerInvariant()));
		if (request.OnlyMedia)
			query = query.Where(p => p.FileIds.Count != 0);
		if (request.Pinned)
			query = query.Where(note => note.User.HasPinned(note));

		return query;
	}

	public static IQueryable<Notification> FilterByGetNotificationsRequest(
		this IQueryable<Notification> query,
		NotificationSchemas.GetNotificationsRequest request
	)
	{
		if (request.AccountId != null)
			query = query.Where(p => p.NotifierId == request.AccountId);
		if (request.Types != null)
			query = query.Where(p => request.Types.SelectMany(NotificationEntity.DecodeType)
			                                .Distinct()
			                                .Contains(p.Type));
		if (request.ExcludeTypes != null)
			query = query.Where(p => !request.ExcludeTypes.SelectMany(NotificationEntity.DecodeType)
			                                 .Distinct()
			                                 .Contains(p.Type));

		return query;
	}

	extension(IQueryable<Note> query)
	{
		public IQueryable<Note> FilterByHomeTimelineRequest(
			TimelineSchemas.HomeTimelineRequest request
		)
		{
			if (request.ExcludeDirect)
				query = query.Where(p => p.Visibility != Note.NoteVisibility.Specified);
			if (request.ExcludeReblogs)
				query = query.Where(p => !p.IsPureRenote);
			if (request.ExcludeQuotes)
				query = query.Where(p => !p.IsQuote);
			if (request.ExcludeReplies)
				query = query.Where(p => (p.Reply == null && p.ReplyUri == null) || p.ReplyUserId == p.UserId);

			return query;
		}

		public IQueryable<Note> FilterByPublicTimelineRequest(
			TimelineSchemas.PublicTimelineRequest request, DatabaseContext db
		)
		{
			if (request.OnlyLocal)
				query = query.Where(p => p.UserHost == null);
			if (request.OnlyRemote)
				query = query.Where(p => p.UserHost != null);
			if (request.OnlyMedia)
				query = query.Where(p => p.FileIds.Count != 0);
			if (request.Bubble)
				query = query.Where(p => p.UserHost == null || db.BubbleInstances.Any(i => i.Host == p.UserHost));

			return query;
		}

		public IQueryable<Note> FilterByHashtagTimelineRequest(
			TimelineSchemas.HashtagTimelineRequest request, DatabaseContext db
		)
		{
			if (request.Any.Count > 0)
				query = query.Where(p => request.Any.Any(t => p.Tags.Contains(t)));
			if (request.All.Count > 0)
				query = query.Where(p => request.All.All(t => p.Tags.Contains(t)));
			if (request.None.Count > 0)
				query = query.Where(p => request.None.All(t => !p.Tags.Contains(t)));

			return query.FilterByPublicTimelineRequest(request, db);
		}
	}

	#pragma warning disable CS8602 // Dereference of a possibly null reference.
// Justification: in the context of nullable EF navigation properties, null values are ignored and therefore irrelevant.
// Source: https://learn.microsoft.com/en-us/ef/core/miscellaneous/nullable-reference-types#navigating-and-including-nullable-relationships

	public static IQueryable<Note> IncludeCommonProperties(this IQueryable<Note> query)
	{
		return query.Include(p => p.User.UserProfile)
		            .Include(p => p.Renote.User.UserProfile)
		            .Include(p => p.Renote.Renote.User.UserProfile)
		            .Include(p => p.Reply.User.UserProfile);
	}

	public static IQueryable<User> IncludeCommonProperties(this IQueryable<User> query)
	{
		return query.Include(p => p.UserProfile);
	}

	public static IQueryable<Bite> IncludeCommonProperties(this IQueryable<Bite> query)
	{
		return query.Include(p => p.TargetNote)
		            .Include(p => p.TargetBite)
		            .Include(p => p.User);
	}

	public static IQueryable<FollowRequest> IncludeCommonProperties(this IQueryable<FollowRequest> query)
	{
		return query.Include(p => p.Follower.UserProfile)
		            .Include(p => p.Followee.UserProfile);
	}

	public static IQueryable<NoteLike> IncludeCommonProperties(this IQueryable<NoteLike> query)
	{
		return query.Include(p => p.Note.User.UserProfile)
		            .Include(p => p.Note.Renote.User.UserProfile)
		            .Include(p => p.Note.Renote.Renote.User.UserProfile)
		            .Include(p => p.Note.Reply.User.UserProfile);
	}

	public static IQueryable<NoteBookmark> IncludeCommonProperties(this IQueryable<NoteBookmark> query)
	{
		return query.Include(p => p.Note.User.UserProfile)
		            .Include(p => p.Note.Renote.User.UserProfile)
		            .Include(p => p.Note.Renote.Renote.User.UserProfile)
		            .Include(p => p.Note.Reply.User.UserProfile);
	}

	public static IQueryable<Notification> IncludeCommonProperties(this IQueryable<Notification> query)
	{
		return query.Include(p => p.Notifiee.UserProfile)
		            .Include(p => p.Notifier.UserProfile)
		            .Include(p => p.Note.User.UserProfile)
		            .Include(p => p.Note.Renote.User.UserProfile)
		            .Include(p => p.Note.Renote.Renote.User.UserProfile)
		            .Include(p => p.Note.Reply.User.UserProfile)
		            .Include(p => p.FollowRequest.Follower.UserProfile)
		            .Include(p => p.FollowRequest.Followee.UserProfile)
		            .Include(p => p.Bite);
	}

	public static IQueryable<Report> IncludeCommonProperties(this IQueryable<Report> query)
	{
		return query.Include(p => p.Reporter.UserProfile)
		            .Include(p => p.TargetUser.UserProfile)
		            .Include(p => p.Assignee.UserProfile)
		            .Include(p => p.Rules)
		            .Include(p => p.Notes)
		            .ThenInclude(p => p.User.UserProfile);
	}
	
	public static IQueryable<InteractionStamp> IncludeCommonProperties(this IQueryable<InteractionStamp> query)
	{
		return query.Include(p => p.Note.User)
		            .Include(p => p.TargetNote.User);
	}

	#pragma warning restore CS8602 // Dereference of a possibly null reference.
}
