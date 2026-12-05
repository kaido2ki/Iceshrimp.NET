using Iceshrimp.Backend.Components.PublicPreview.Schemas;
using Iceshrimp.Backend.Core.Configuration;
using Iceshrimp.Backend.Core.Database;
using Iceshrimp.Backend.Core.Database.Tables;
using Iceshrimp.Backend.Core.Extensions;
using Iceshrimp.Backend.Core.Services;
using Iceshrimp.Utils.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Iceshrimp.Backend.Components.PublicPreview.Renderers;

public class NoteRenderer(
	DatabaseContext db,
	UserRenderer userRenderer,
	MfmRenderer mfm,
	EmojiService emojiSvc,
	MediaProxyService mediaProxy,
	IOptions<Config.InstanceSection> instance,
	IOptionsSnapshot<Config.SecuritySection> security
) : IScopedService
{
	public async Task<PreviewNote?> RenderOne(Note? note)
	{
		if (note == null) return null;

		var allNotes = ((Note?[]) [note, note.Reply, note.Renote]).NotNull().ToList();

		var mentions    = await GetMentionsAsync(allNotes);
		var emoji       = await GetEmojiAsync(allNotes);
		var users       = await GetUsersAsync(allNotes);
		var attachments = await GetAttachmentsAsync(allNotes);
		var polls       = await GetPollsAsync(allNotes);
		var reactions   = await GetReactionsAsync(allNotes);

		return Render(note, users, mentions, emoji, attachments, polls, reactions);
	}

	private PreviewNote Render(
		Note note, Dictionary<string, PreviewUser> users, Dictionary<string, List<Note.MentionedUser>> mentions,
		Dictionary<string, List<Emoji>> emoji, Dictionary<string, List<PreviewAttachment>?> attachments,
		Dictionary<string, PreviewPoll> polls, List<PreviewReaction> reactions
	)
	{
		var renderedText = mfm.Render(note.Text, note.User.Host, mentions.GetValueOrDefault(note.Id) ?? [], emoji.GetValueOrDefault(note.Id) ?? [], "span", attachments.GetValueOrDefault(note.Id) ?? [], true);
		var inlineMediaUrls = renderedText?.InlineMedia.Select(m => m.Src).ToArray() ?? [];
		var reply = note.Reply != null ? Render(note.Reply, users, mentions, emoji, attachments, polls, reactions) : null;

		var res = new PreviewNote
		{
			Id                = note.Id,
			User              = users[note.User.Id],
			Text              = renderedText?.Html,
			Cw                = note.Cw,
			RawText           = note.Text,
			Uri               = note.Uri ?? note.GetPublicUri(instance.Value),
			QuoteUrl          = note.Renote?.Url ?? note.Renote?.Uri ?? note.Renote?.GetPublicUriOrNull(instance.Value),
			QuoteInaccessible = note.Renote?.VisibilityIsPublicOrHome == false,
			Attachments       = attachments.GetValueOrDefault(note.Id)?.Where(p => !inlineMediaUrls.Contains(p.Url)).ToList(),
			Poll              = polls.GetValueOrDefault(note.Id),
			CreatedAt         = note.CreatedAt,
			UpdatedAt         = note.UpdatedAt,
			RepliesCount      = note.RepliesCount,
			RenoteCount       = note.RenoteCount,
			LikeCount         = note.LikeCount,
			Reactions         = reactions.Where(p => p.NoteId == note.Id).ToList(),
			Reply             = reply,
			ReplyId           = note.ReplyId
		};

		return res;
	}

	private async Task<Dictionary<string, List<Note.MentionedUser>>> GetMentionsAsync(List<Note> notes)
	{
		var mentions = notes.SelectMany(n => n.Mentions).Distinct().ToList();
		if (mentions.Count == 0) return notes.ToDictionary<Note, string, List<Note.MentionedUser>>(p => p.Id, _ => []);

		var users = await db.Users.Where(p => mentions.Contains(p.Id))
		                    .ToDictionaryAsync(p => p.Id,
		                                       p => new Note.MentionedUser
		                                       {
			                                       Host     = p.Host,
			                                       Uri      = p.Uri ?? p.GetPublicUri(instance.Value),
			                                       Url      = p.UserProfile?.Url,
			                                       Username = p.Username
		                                       });
		return notes.ToDictionary(p => p.Id,
		                          p => users.Where(u => p.Mentions.Contains(u.Key)).Select(u => u.Value).ToList());
	}

	private async Task<Dictionary<string, List<Emoji>>> GetEmojiAsync(List<Note> notes)
	{
		var ids = notes.SelectMany(n => n.Emojis).Distinct().ToList();
		if (ids.Count == 0) return notes.ToDictionary<Note, string, List<Emoji>>(p => p.Id, _ => []);

		var emoji = await db.Emojis.Where(p => ids.Contains(p.Id)).ToListAsync();
		return notes.ToDictionary(p => p.Id, p => emoji.Where(e => p.Emojis.Contains(e.Id)).ToList());
	}

	private async Task<Dictionary<string, PreviewUser>> GetUsersAsync(List<Note> notes)
	{
		if (notes is []) return [];
		return await userRenderer.RenderManyAsync(notes.Select(p => p.User).Distinct().ToList())
		                         .ContinueWithResult(p => p.ToDictionary(i => i.Id, i => i));
	}

	private async Task<Dictionary<string, List<PreviewAttachment>?>> GetAttachmentsAsync(List<Note> notes)
	{
		if (security.Value.PublicPreview is Enums.PublicPreview.RestrictedNoMedia)
			return notes.ToDictionary<Note, string, List<PreviewAttachment>?>(p => p.Id,
			                                                                  p => p.FileIds is [] ? null : []);

		var ids   = notes.SelectMany(p => p.FileIds).ToList();
		var files = await db.DriveFiles.Where(p => ids.Contains(p.Id)).ToListAsync();
		return notes
			.ToDictionary<Note, string, List<PreviewAttachment>?>(p => p.Id,
			                                                      p => files
			                                                           .Where(f => p.FileIds.Contains(f.Id))
			                                                           .Select(f => new PreviewAttachment
			                                                           {
				                                                           MimeType  = f.Type,
				                                                           Url       = mediaProxy.GetProxyUrl(f),
				                                                           Name      = f.Name,
				                                                           Alt       = f.Comment,
				                                                           Sensitive = f.IsSensitive
			                                                           })
			                                                           .ToList());
	}

	private async Task<Dictionary<string, PreviewPoll>> GetPollsAsync(List<Note> notes)
	{
		if (notes is []) return new Dictionary<string, PreviewPoll>();
		var ids = notes.Select(p => p.Id).ToList();
		var polls = await db.Polls
		                    .Where(p => ids.Contains(p.NoteId))
		                    .ToListAsync();

		return polls.ToDictionary(p => p.NoteId,
		                          p => new PreviewPoll
		                          {
			                          ExpiresAt   = p.ExpiresAt,
			                          Multiple    = p.Multiple,
			                          Choices     = p.Choices.Zip(p.Votes).Select(c => (c.First, c.Second)).ToList(),
			                          VotersCount = p.VotersCount
		                          });
	}
	
	private async Task<List<PreviewReaction>> GetReactionsAsync(List<Note> notes)
	{
		if (notes.Count == 0) return [];
		var counts = notes.ToDictionary(p => p.Id, p => p.Reactions);
		var res = await db.NoteReactions
		                  .Where(p => notes.Contains(p.Note))
		                  .GroupBy(p => new { p.NoteId, p.Reaction })
		                  .Select(p => new PreviewReaction
		                  {
			                  NoteId    = p.First().NoteId,
			                  Count     = (int)counts[p.First().NoteId].GetValueOrDefault(p.First().Reaction, 1),
			                  Name      = p.First().Reaction,
			                  Url       = null,
			                  Sensitive = false
		                  })
		                  .ToListAsync();

		foreach (var item in res.Where(item => item.Name.StartsWith(':')))
		{
			var hit = await emojiSvc.ResolveEmojiAsync(item.Name);
			if (hit == null) continue;
			item.Url       = hit.GetAccessUrl(instance.Value);
			item.Sensitive = hit.Sensitive;
		}

		return res;
	}

	private static IEnumerable<Note> CollectChildNotes(Note note, HashSet<Note> hits)
	{
		if (!hits.Add(note)) return [];
		var replies = note.Reply != null ? CollectChildNotes(note.Reply, hits) : [];
		var renotes = note.Renote != null ? CollectChildNotes(note.Renote, hits) : [];
		return replies.Concat(renotes).Prepend(note);
	}

	private static IEnumerable<Note> CollectChildNotes(params IEnumerable<Note> notes)
	{
		HashSet<Note> hits = [];
		return notes.SelectMany(p => CollectChildNotes(p, hits));
	}

	public async Task<List<PreviewNote>> RenderManyAsync(List<Note> notes)
	{
		if (notes is []) return [];
		var allNotes    = CollectChildNotes(notes).ToList();
		var users       = await GetUsersAsync(allNotes);
		var mentions    = await GetMentionsAsync(allNotes);
		var emoji       = await GetEmojiAsync(allNotes);
		var attachments = await GetAttachmentsAsync(allNotes);
		var polls       = await GetPollsAsync(allNotes);
		var reactions   = await GetReactionsAsync(allNotes);
		return notes.Select(p => Render(p, users, mentions, emoji, attachments, polls, reactions)).ToList();
	}
}
