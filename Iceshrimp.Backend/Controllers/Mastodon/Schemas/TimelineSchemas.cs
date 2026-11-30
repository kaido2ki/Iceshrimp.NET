using Microsoft.AspNetCore.Mvc;

namespace Iceshrimp.Backend.Controllers.Mastodon.Schemas;

public abstract class TimelineSchemas
{
	public class HomeTimelineRequest
	{
		[FromQuery(Name = "exclude_direct")]  public bool ExcludeDirect  { get; set; } = false;
		[FromQuery(Name = "exclude_reblogs")] public bool ExcludeReblogs { get; set; } = false;
		[FromQuery(Name = "exclude_quotes")]  public bool ExcludeQuotes  { get; set; } = false;
		[FromQuery(Name = "exclude_replies")] public bool ExcludeReplies { get; set; } = false;
	}

	public class PublicTimelineRequest
	{
		[FromQuery(Name = "local")]      public bool OnlyLocal  { get; set; } = false;
		[FromQuery(Name = "remote")]     public bool OnlyRemote { get; set; } = false;
		[FromQuery(Name = "only_media")] public bool OnlyMedia  { get; set; } = false;

		// Akkoma extensions
		[FromQuery(Name = "bubble")] public bool Bubble { get; set; } = false;
	}

	public class HashtagTimelineRequest : PublicTimelineRequest
	{
		[FromQuery(Name = "any")]  public List<string> Any  { get; set; } = [];
		[FromQuery(Name = "all")]  public List<string> All  { get; set; } = [];
		[FromQuery(Name = "none")] public List<string> None { get; set; } = [];
	}
}