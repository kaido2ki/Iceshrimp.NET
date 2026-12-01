using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using Iceshrimp.Backend.Core.Configuration;
using Iceshrimp.Backend.Core.Database.Tables;
using Iceshrimp.Backend.Core.Federation.ActivityStreams.Types;
using Iceshrimp.Backend.Core.Federation.Cryptography;
using Iceshrimp.Backend.Core.Helpers;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using VDS.RDF.JsonLd;
using VDS.RDF.JsonLd.Syntax;

namespace Iceshrimp.Backend.Core.Federation.ActivityStreams;

public static class LdHelpers
{
	private static readonly Dictionary<string, RemoteDocument> PreloadedContexts = new()
	{
		["https://purl.archive.org/socialweb/webfinger"] = GetPreloadedContext("wf.json"),
		["https://www.w3.org/ns/activitystreams"]        = GetPreloadedContext("as.json"),
		["https://purl.archive.org/miscellany"]          = GetPreloadedContext("miscellany.json"),
		["https://w3id.org/security/v1"]                 = GetPreloadedContext("security.json"),
		["https://w3id.org/identity/v1"]                 = GetPreloadedContext("identity.json"),
		["http://joinmastodon.org/ns"]                   = GetPreloadedContext("toot.json"),
		["https://gotosocial.org/ns"]                    = GetPreloadedContext("gts.json"),
		["http://schema.org/"]                           = GetPreloadedContext("schema.json"),
		["litepub-0.1"]                                  = GetPreloadedContext("litepub.json")
	};

	private static readonly ConcurrentDictionary<string, RemoteDocument> ContextCache = new();

	private static readonly JToken FederationContext = GetPreloadedDocument("iceshrimp.json");

	// Nonstandard extensions to the AS context need to be loaded in to fix federation with certain AP implementations
	// Superset of the ActivityPub Miscellaneous Terms context (miscellany.json)
	private static readonly JToken ASExtensions = GetPreloadedDocument("as-extensions.json");

	private static readonly JsonLdProcessorOptions Options = new()
	{
		DocumentLoader     = CustomLoader,
		ExpandContext      = ASExtensions,
		ProcessingMode     = JsonLdProcessingMode.JsonLd11,
		KeepIRIs           = [$"{Constants.ActivityStreamsNs}#Public"],
		DisallowedKeywords = ["@reverse", "@graph", "@included"],
		ForceArray         = [
			$"{Constants.ActivityStreamsNs}#tag",
			$"{Constants.ActivityStreamsNs}#attachment",
			$"{Constants.ActivityStreamsNs}#to",
			$"{Constants.ActivityStreamsNs}#cc",
			$"{Constants.ActivityStreamsNs}#bcc",
			$"{Constants.ActivityStreamsNs}#bto",
			$"{Constants.ActivityStreamsNs}#alsoKnownAs",
			"http://joinmastodon.org/ns#attributionDomains"
		],

		// separated for readability
		RemoveUnusedInlineContextProperties = true,
		SafeMode = true
	};

	public static readonly JsonSerializerSettings JsonSerializerSettings = new()
	{
		NullValueHandling = NullValueHandling.Ignore, DateTimeZoneHandling = DateTimeZoneHandling.Utc
	};

	private static readonly JsonSerializer JsonSerializer = new()
	{
		NullValueHandling = NullValueHandling.Ignore, DateTimeZoneHandling = DateTimeZoneHandling.Utc
	};

	private static JToken GetPreloadedDocument(string filename) =>
		JToken.Parse(AssemblyHelpers.GetEmbeddedResource($"contexts.{filename}"));

	private static RemoteDocument GetPreloadedContext(string filename) => new()
	{
		Document = GetPreloadedDocument(filename)
	};

	[SuppressMessage("ReSharper", "ExplicitCallerInfoArgument", Justification = "CustomLoader is not clear enough")]
	private static RemoteDocument CustomLoader(Uri uri, JsonLdLoaderOptions jsonLdLoaderOptions)
	{
		using var activity = Telemetry.ActivitySource.StartActivity("Load Context");
		activity?.AddTag("uri", uri);
		
		var key = uri.AbsolutePath == "/schemas/litepub-0.1.jsonld" ? "litepub-0.1" : uri.ToString();
		if (!PreloadedContexts.TryGetValue(key, out var result))
			ContextCache.TryGetValue(key, out result);

		if (result != null)
		{
			result.ContextUrl = uri;
			return result;
		}

		//TODO: cache in postgres with ttl 24h
		result = DefaultDocumentLoader.LoadJson(uri, jsonLdLoaderOptions);
		ContextCache.TryAdd(uri.ToString(), result);

		// Cleanup to make sure this doesn't take up more and more memory
		while (ContextCache.Count > 20)
		{
			var hit = ContextCache.Keys.FirstOrDefault();
			if (hit == null) break;
			var success = ContextCache.TryRemove(hit, out _);
			if (!success) break;
		}

		return result;
	}

	extension(ASActivity activity)
	{
		public async Task<string> SignAndCompactAsync(UserKeypair keypair)
		{
			var expanded = Expand(activity) ?? throw new Exception("Failed to expand activity");
			var signed = await LdSignature.SignAsync(expanded, keypair.PrivateKey,
			                                         activity.Actor?.PublicKey?.Id ?? $"{activity.Actor!.Id}#main-key") ??
			             throw new Exception("Failed to sign activity");
			var compacted = Compact(signed) ?? throw new Exception("Failed to compact signed activity");
			var payload   = JsonConvert.SerializeObject(compacted, JsonSerializerSettings);

			return payload;
		}

		public string CompactToPayload()
		{
			var compacted = Compact(activity) ?? throw new Exception("Failed to compact signed activity");
			var payload   = JsonConvert.SerializeObject(compacted, JsonSerializerSettings);

			return payload;
		}
	}

	public static JObject Compact(this ASObject obj)
	{
		return Compact((object)obj) ?? throw new Exception("Failed to compact JSON-LD payload");
	}

	public static JObject Compact(object obj)
	{
		return Compact(JToken.FromObject(obj, JsonSerializer)) ??
		       throw new Exception("Failed to compact JSON-LD payload");
	}

	public static JArray Expand(object obj)
	{
		return Expand(JToken.FromObject(obj, JsonSerializer)) ??
		       throw new Exception("Failed to expand JSON-LD payload");
	}

	public static JObject Compact(JToken? json)
	{
		using var _ = Telemetry.ActivitySource.StartActivity();
		return JsonLdProcessor.Compact(json, FederationContext, Options);
	}

	public static JArray Expand(JToken? json)
	{
		using var _ = Telemetry.ActivitySource.StartActivity();
		var res = JsonLdProcessor.Expand(json, Options);
		if (res.Count > 1) throw new Exception("Expansion resulted in more than one object, rejecting");
		return res;
	}

	public static string Canonicalize(JArray json)
	{
		return JsonLdProcessor.Canonicalize(json, safeMode: true);
	}

	public static string Canonicalize(JObject json)
	{
		return JsonLdProcessor.Canonicalize([json], safeMode: true);
	}
}
