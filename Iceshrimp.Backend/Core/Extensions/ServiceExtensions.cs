using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Threading.RateLimiting;
using System.Xml.Linq;
using Iceshrimp.Backend.Core.Configuration;
using Iceshrimp.Backend.Core.Database;
using Iceshrimp.Backend.Core.Middleware;
using Iceshrimp.Backend.SignalR.Authentication;
using Iceshrimp.Shared.Configuration;
using Iceshrimp.Shared.Schemas.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Components.Endpoints;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.AuthenticatedEncryption;
using Microsoft.AspNetCore.DataProtection.AuthenticatedEncryption.ConfigurationModel;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;

namespace Iceshrimp.Backend.Core.Extensions;

public static class ServiceExtensions
{
	extension(IServiceCollection services)
	{
		public void ConfigureServices()
		{
			services.Configure<JsonOptions>(options =>
			{
				options.SerializerOptions.PropertyNamingPolicy = JsonSerialization.Options.PropertyNamingPolicy;
				foreach (var converter in JsonSerialization.Options.Converters)
					options.SerializerOptions.Converters.Add(converter);
			});

			services.Configure<Microsoft.AspNetCore.Mvc.JsonOptions>(options =>
			{
				options.JsonSerializerOptions.PropertyNamingPolicy = JsonSerialization.Options.PropertyNamingPolicy;
				options.JsonSerializerOptions.MaxDepth             = 256;
				foreach (var converter in JsonSerialization.Options.Converters)
					options.JsonSerializerOptions.Converters.Add(converter);
			});

			services.PostConfigure<RazorComponentsServiceOptions>(BlazorSsrHandoffMiddleware.DisableBlazorJsInitializers);
		}

		public void AddDatabaseContext(IConfiguration configuration)
		{
			var config = configuration.GetSection("Database").Get<Config.DatabaseSection>() ??
			             throw new Exception("Failed to initialize database: Failed to load configuration");

			var dataSource = DatabaseContext.GetDataSource(config);
			services.AddDbContext<DatabaseContext>(options => { DatabaseContext.Configure(options, dataSource, config); });
			services.AddKeyedDatabaseContext<DatabaseContext>("cache");
			services.AddDataProtection()
			        .PersistKeysToDbContextAsync<DatabaseContext>()
			        .UseCryptographicAlgorithms(new AuthenticatedEncryptorConfiguration
			        {
				        EncryptionAlgorithm = EncryptionAlgorithm.AES_256_CBC,
				        ValidationAlgorithm = ValidationAlgorithm.HMACSHA256
			        });
		}

		private void AddKeyedDatabaseContext<T>(
			string key, ServiceLifetime contextLifetime = ServiceLifetime.Scoped
		) where T : DbContext
		{
			services.TryAdd(new ServiceDescriptor(typeof(T), key, typeof(T), contextLifetime));
		}

		public void AddOpenApiWithOptions()
		{
			services.AddEndpointsApiExplorer();
			services.AddSwaggerGen(options =>
			{
				options.SupportNonNullableReferenceTypes();

				var version = new Config.InstanceSection().Version;
				options.SwaggerDoc("iceshrimp", new OpenApiInfo { Title  = "Iceshrimp.NET", Version = version });
				options.SwaggerDoc("federation", new OpenApiInfo { Title = "Federation", Version    = version });
				options.SwaggerDoc("mastodon", new OpenApiInfo { Title   = "Mastodon", Version      = version });

				options.AddSecurityDefinition("iceshrimp",
				                              new OpenApiSecurityScheme
				                              {
					                              Name   = "Authorization token",
					                              In     = ParameterLocation.Header,
					                              Type   = SecuritySchemeType.Http,
					                              Scheme = "bearer"
				                              });
				options.AddSecurityDefinition("mastodon",
				                              new OpenApiSecurityScheme
				                              {
					                              Name   = "Authorization token",
					                              In     = ParameterLocation.Header,
					                              Type   = SecuritySchemeType.Http,
					                              Scheme = "bearer"
				                              });

				options.AddFilters();

				// Include XML comments from Iceshrimp.Backend
				options.IncludeXmlComments(Assembly.GetExecutingAssembly(), true);
				// Include XML comments from Iceshrimp.Shared
				options.IncludeXmlComments(typeof(AuthResponse).Assembly);
			});
		}

		public void AddSlidingWindowRateLimiter(IConfiguration configuration)
		{
			var enabled = configuration.GetSection("Instance").Get<Config.InstanceSection>()?.EnableRateLimits ?? true;
			if (!enabled) return;
			
			//TODO: rate limit status headers - maybe switch to https://github.com/stefanprodan/AspNetCoreRateLimit?
			//TODO: alternatively just write our own
			services.AddRateLimiter(options =>
			{
				var sliding = new SlidingWindowRateLimiterOptions
				{
					PermitLimit          = 500,
					SegmentsPerWindow    = 60,
					Window               = TimeSpan.FromSeconds(60),
					QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
					QueueLimit           = 0
				};

				var auth = new SlidingWindowRateLimiterOptions
				{
					PermitLimit          = 10,
					SegmentsPerWindow    = 60,
					Window               = TimeSpan.FromSeconds(60),
					QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
					QueueLimit           = 0
				};

				var strict = new SlidingWindowRateLimiterOptions
				{
					PermitLimit          = 3,
					SegmentsPerWindow    = 60,
					Window               = TimeSpan.FromSeconds(60),
					QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
					QueueLimit           = 0
				};

				var imports = new SlidingWindowRateLimiterOptions
				{
					PermitLimit          = 2,
					SegmentsPerWindow    = 30,
					Window               = TimeSpan.FromMinutes(30),
					QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
					QueueLimit           = 0
				};
			
				var proxy = new SlidingWindowRateLimiterOptions
				{
					PermitLimit          = 10,
					SegmentsPerWindow    = 10,
					Window               = TimeSpan.FromSeconds(10),
					QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
					QueueLimit           = 0
				};

				// @formatter:off
				options.AddPolicy("sliding", ctx => RateLimitPartition.GetSlidingWindowLimiter(ctx.GetRateLimitPartition(false),_ => sliding));
				options.AddPolicy("auth", ctx => RateLimitPartition.GetSlidingWindowLimiter(ctx.GetRateLimitPartition(false), _ => auth));
				options.AddPolicy("strict", ctx => RateLimitPartition.GetSlidingWindowLimiter(ctx.GetRateLimitPartition(true), _ => strict));
				options.AddPolicy("imports", ctx => RateLimitPartition.GetSlidingWindowLimiter(ctx.GetRateLimitPartition(true), _ => imports));
				options.AddPolicy("proxy", ctx => RateLimitPartition.GetSlidingWindowLimiter(ctx.GetRateLimitPartition(true), _ => proxy));
				// @formatter:on

				options.OnRejected = async (context, token) =>
				{
					context.HttpContext.Response.StatusCode  = 429;
					context.HttpContext.Response.ContentType = "application/json";
					var res = new ErrorResponse(new Exception())
					{
						Error      = "Too Many Requests",
						StatusCode = 429,
						RequestId  = context.HttpContext.TraceIdentifier
					};
					await context.HttpContext.Response.WriteAsJsonAsync(res, token);
				};
			});
		}

		public void AddCorsPolicies(IConfiguration configuration)
		{
			var config = configuration.GetSection("Instance").Get<Config.InstanceSection>() ??
			             throw new Exception("Failed to initialize CORS policies: Failed to load configuration");

			services.AddCors(options =>
			{
				options.AddPolicy("well-known", policy =>
				{
					policy.WithOrigins("*")
					      .WithMethods("GET")
					      .WithHeaders("Accept")
					      .WithExposedHeaders("Vary");
				});
				options.AddPolicy("drive", policy =>
				{
					policy.WithOrigins("*")
					      .WithMethods("GET", "HEAD");
				});
				options.AddPolicy("iceshrimp", policy =>
				{
					policy.WithOrigins("*")
					      .WithMethods("GET", "HEAD", "POST", "PUT", "PATCH", "DELETE", "CONNECT")
					      .WithHeaders("Authorization", "Content-Type", "Idempotency-Key")
					      .WithExposedHeaders("Link", "Connection", "Sec-Websocket-Accept", "Upgrade");
				});
				options.AddPolicy("iceshrimp-trusted", policy =>
				{
					policy.WithOrigins(config.AdditionalDomainsArray)
					      .WithMethods("GET", "HEAD", "POST", "PUT", "PATCH", "DELETE", "CONNECT")
					      .WithHeaders("Authorization", "Content-Type", "Idempotency-Key")
					      .WithExposedHeaders("Link", "Connection", "Sec-Websocket-Accept", "Upgrade");
				});
				options.AddPolicy("mastodon", policy =>
				{
					policy.WithOrigins("*")
					      .WithMethods("GET", "HEAD", "POST", "PUT", "PATCH", "DELETE", "CONNECT")
					      .WithHeaders("Authorization", "Content-Type", "Idempotency-Key")
					      .WithExposedHeaders("Link", "Connection", "Sec-Websocket-Accept", "Upgrade");
				});
				options.AddPolicy("fallback", policy =>
				{
					policy.WithOrigins("*")
					      .WithMethods("GET", "HEAD", "POST", "PUT", "PATCH", "DELETE", "CONNECT")
					      .WithHeaders("Authorization", "Content-Type", "Idempotency-Key")
					      .WithExposedHeaders("Link", "Connection", "Sec-Websocket-Accept", "Upgrade");
				});
				options.AddPolicy("openapi", policy =>
				{
					policy.WithOrigins("*")
					      .WithMethods("GET");
				});
			});
		}

		public void AddAuthorizationPolicies()
		{
			services.AddAuthorizationBuilder()
			        .AddPolicy("HubAuthorization", policy =>
			        {
				        policy.Requirements.Add(new HubAuthorizationRequirement());
				        policy.AuthenticationSchemes = ["HubAuthenticationScheme"];
			        });

			services.AddAuthentication(options =>
			{
				options.AddScheme<HubAuthenticationHandler>("HubAuthenticationScheme", null);

				// Add a stub authentication handler to bypass strange ASP.NET Core >=7.0 defaults
				// Ref: https://github.com/dotnet/aspnetcore/issues/44661
				options.AddScheme<IAuthenticationHandler>("StubAuthenticationHandler", null);
			});
		}

		public void AddOutputCacheWithOptions()
		{
			services.AddOutputCache(options =>
			{
				options.AddPolicy("conditional", o => o.With(ctx => ctx.HttpContext.ShouldCacheOutput()));
				options.AddPolicy("federation", o => o.SetVaryByHeader("Accept").Expire(TimeSpan.FromSeconds(60)));
				options.DefaultExpirationTimeSpan = TimeSpan.FromDays(365);
			});
		}
	}
}

public static partial class HttpContextExtensions
{
	private const string CacheKey = "shouldCache";

	extension(HttpContext ctx)
	{
		public string GetRateLimitPartition(bool includeRoute) =>
			(includeRoute ? ctx.Request.Path.ToString() + "#" : "") + (GetRateLimitPartitionInternal(ctx) ?? "");

		private string? GetRateLimitPartitionInternal() =>
			ctx.GetUser()?.Id ??
			ctx.Request.Headers["X-Forwarded-For"].FirstOrDefault() ??
			ctx.Connection.RemoteIpAddress?.ToString();

		public void CacheOutput() => ctx.Items[CacheKey] = true;

		public bool ShouldCacheOutput() =>
			ctx.Items.TryGetValue(CacheKey, out var s) && s is true;
	}
}

#region AsyncDataProtection handlers

/// <summary>
///     Async equivalent of EntityFrameworkCoreDataProtectionExtensions.PersistKeysToDbContext.
///     Required because Npgsql doesn't support the non-async APIs when using connection multiplexing, and the stock
///     version EFCore API calls their blocking equivalents.
/// </summary>
file static class DataProtectionExtensions
{
	// ReSharper disable once InconsistentNaming
	public static IDataProtectionBuilder PersistKeysToDbContextAsync<TContext>(this IDataProtectionBuilder builder)
		where TContext : DbContext, IDataProtectionKeyContext
	{
		builder.Services.AddSingleton<IConfigureOptions<KeyManagementOptions>>(services =>
		{
			var loggerFactory = services.GetService<ILoggerFactory>() ?? NullLoggerFactory.Instance;
			return new ConfigureOptions<KeyManagementOptions>(options => options.XmlRepository =
				                                                  new EntityFrameworkCoreXmlRepositoryAsync<
					                                                  TContext>(services, loggerFactory));
		});
		return builder;
	}
}

// ReSharper disable once InconsistentNaming
file sealed class EntityFrameworkCoreXmlRepositoryAsync<TContext> : IXmlRepository
	where TContext : DbContext, IDataProtectionKeyContext
{
	private readonly IServiceProvider _services;

	[DynamicDependency(DynamicallyAccessedMemberTypes.PublicProperties, typeof(DataProtectionKey))]
	public EntityFrameworkCoreXmlRepositoryAsync(IServiceProvider services, ILoggerFactory loggerFactory)
	{
		ArgumentNullException.ThrowIfNull(loggerFactory);
		_services = services ?? throw new ArgumentNullException(nameof(services));
	}

	public IReadOnlyCollection<XElement> GetAllElements()
	{
		return GetAllElementsCore().ToBlockingEnumerable().ToList().AsReadOnly();

		[SuppressMessage("ReSharper", "InconsistentNaming")]
		async IAsyncEnumerable<XElement> GetAllElementsCore()
		{
			using var scope = _services.CreateScope();
			var @enum = scope.ServiceProvider.GetRequiredService<TContext>()
			                 .DataProtectionKeys
			                 .AsNoTracking()
			                 .AsAsyncEnumerable();

			await foreach (var dataProtectionKey in @enum)
			{
				if (!string.IsNullOrEmpty(dataProtectionKey.Xml))
					yield return XElement.Parse(dataProtectionKey.Xml);
			}
		}
	}

	public void StoreElement(XElement element, string friendlyName)
	{
		using var scope           = _services.CreateAsyncScope();
		using var requiredService = scope.ServiceProvider.GetRequiredService<TContext>();
		requiredService.DataProtectionKeys.Add(new DataProtectionKey
		{
			FriendlyName = friendlyName,
			Xml          = element.ToString(SaveOptions.DisableFormatting)
		});
		requiredService.SaveChangesAsync().Wait();
	}
}

#endregion