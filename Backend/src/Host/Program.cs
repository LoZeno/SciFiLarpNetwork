using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using JasperFx;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Formatters;
using Microsoft.OpenApi;
using SciFiLarpNetwork.Backend.Api;
using SciFiLarpNetwork.Backend.Api.BreachAlerts;
using SciFiLarpNetwork.Backend.Api.Breaches;
using SciFiLarpNetwork.Backend.Api.Computers;
using SciFiLarpNetwork.Backend.Api.Contacts;
using SciFiLarpNetwork.Backend.Api.Mailbox;
using SciFiLarpNetwork.Backend.Api.DatapadReaders;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Api.ErrorResponses;
using SciFiLarpNetwork.Backend.Api.HackingLog;
using SciFiLarpNetwork.Backend.Api.HackingPlugs;
using SciFiLarpNetwork.Backend.Api.CardIdentifications;
using SciFiLarpNetwork.Backend.Api.MedicalAnalyses;
using SciFiLarpNetwork.Backend.Api.WorkbenchProducts;
using SciFiLarpNetwork.Backend.Api.Workbenches;
using SciFiLarpNetwork.Backend.Application.Workbenches;
using SciFiLarpNetwork.Backend.Api.Messages;
using SciFiLarpNetwork.Backend.Api.NewsFeeds;
using SciFiLarpNetwork.Backend.Api.PlayerLive;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.Administration;
using SciFiLarpNetwork.Backend.Application.EventSourcing;
using SciFiLarpNetwork.Backend.Application.HackingLog;
using SciFiLarpNetwork.Backend.Application.HackingPlugs;
using SciFiLarpNetwork.Backend.Application.Mailbox;
using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Backend.Infrastructure;
using SciFiLarpNetwork.Backend.Infrastructure.CharacterCards;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Backend.Api.EventPrints;
using SciFiLarpNetwork.Backend.Api.Storages;

var operatorCommand = args.SingleOrDefault(argument => argument is "--bootstrap-admin" or "--recover-admin");
var hostArguments = operatorCommand is null
    ? args
    : args.Where(argument => !string.Equals(argument, operatorCommand, StringComparison.Ordinal)).ToArray();
// Only a command word such as "projections" reaches Marten's command line, so a normal start never depends on it.
var isMartenCommand = operatorCommand is null && args.Length > 0 && !args[0].StartsWith('-');
if (isMartenCommand && string.Equals(args[0], "describe", StringComparison.OrdinalIgnoreCase))
{
    await Console.Error.WriteLineAsync("The command 'describe' is switched off, because it prints every setting, passwords included.");
    return 1;
}

var builder = WebApplication.CreateBuilder(hostArguments);
if (isMartenCommand)
{
    builder.Host.ApplyJasperFxExtensions();
}

builder.Services
    .AddControllers(options =>
    {
        options.ReturnHttpNotAcceptable = true;
    })
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
    });

builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var responseFactory = context.HttpContext.RequestServices.GetRequiredService<IApiErrorResponseFactory>();
        var response = responseFactory.CreateFromModelState(context.HttpContext, context.ModelState);

        return new ObjectResult(response)
        {
            StatusCode = StatusCodes.Status400BadRequest,
            ContentTypes = { SirenMediaTypes.Json }
        };
    };
});

builder.Services.Configure<MvcOptions>(options =>
{
    var jsonOutputFormatter = options.OutputFormatters
        .OfType<SystemTextJsonOutputFormatter>()
        .Single();
    jsonOutputFormatter.SupportedMediaTypes.Add(SirenMediaTypes.Json);
});

builder.Services.AddSingleton<IApplicationText, ApplicationText>();
builder.Services.AddSingleton<EventPrintCatalogs>();
builder.Services.AddSingleton<WorkbenchProductCards>();
builder.Services.AddSingleton<CharacterSessionResources>();
builder.Services.AddSingleton<CharacterSessionCheck>();
builder.Services.AddSingleton<HackingSessionCheck>();
builder.Services.AddSingleton(MailboxResources.Feature);
builder.Services.AddSingleton(NewsFeedResources.Feature);
builder.Services.AddSingleton(ContactResources.Feature);
builder.Services.AddSingleton(StorageResources.Feature);
builder.Services.AddSingleton(DatapadReaderResources.Feature);
builder.Services.AddSingleton(IdentifiableCardKind.Item.Feature);
builder.Services.AddSingleton(IdentifiableCardKind.Substance.Feature);
builder.Services.AddSingleton(MedicalAnalysisResources.Feature);
builder.Services.AddSingleton(WorkbenchRoute.MedicalChemistryLab.Feature);
builder.Services.AddSingleton(WorkbenchRoute.BiochemistryLab.Feature);
builder.Services.AddSingleton(WorkbenchRoute.TechnicalWorkbench.Feature);
builder.Services.AddSingleton(ComputerResources.Feature);
builder.Services.AddSingleton(BreachAlertResources.Feature);
builder.Services.AddSingleton(CharacterProductResources.Feature);
builder.Services.AddSingleton<IApiErrorResponseFactory, ApiErrorResponseFactory>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<IEventActorContext, HttpEventActorContext>();
try
{
    builder.Services.AddEventStore(
        builder.Configuration,
        builder.Environment,
        isMartenCommand ? SchemaCommands.ConnectionOf(args[0]) : EventStoreConnection.Runtime);
}
catch (EventStoreStartException exception)
{
    await Console.Error.WriteLineAsync(exception.Message);
    return 1;
}

builder.Services.AddSignalR();
builder.Services.AddSingleton<IMessageNotifications, SignalRMessageNotifications>();
builder.Services.AddSingleton<IWorkbenchProductNotifications, SignalRWorkbenchProductNotifications>();
builder.Services.AddSingleton<IHackingPlugNotifications, SignalRHackingPlugNotifications>();
builder.Services.AddSingleton<IHackingLogNotifications, SignalRHackingLogNotifications>();
builder.Services.AddSingleton<PlayerConnections>();
builder.Services.AddSingleton<PlayerSessionCheck>();
builder.Services.AddSingleton<IPlayerNotifications, SignalRPlayerNotifications>();
builder.Services.AddSingleton<PlayerConnectionSweep>();
builder.Services.AddHostedService(services => services.GetRequiredService<PlayerConnectionSweep>());
builder.Services.AddCardPrinting(builder.Configuration);
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddAdministratorSignInRateLimit(builder.Configuration);
builder.Services.AddProblemDetails();
builder.Services
    .AddAuthentication(AdministratorSessionAuthenticationHandler.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, AdministratorSessionAuthenticationHandler>(
        AdministratorSessionAuthenticationHandler.SchemeName,
        _ => { });
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(
        AdministratorAuthorizationPolicies.Read,
        policy => policy.RequireRole(AdministratorRoles.Reader, AdministratorRoles.Administrator));
    options.AddPolicy(
        AdministratorAuthorizationPolicies.Write,
        policy => policy.RequireRole(AdministratorRoles.Administrator));
});
builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, SirenAuthorizationMiddlewareResultHandler>();
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer((document, _, _) =>
    {
        var pathBase = builder.Configuration["PathBase"];
        if (!string.IsNullOrWhiteSpace(pathBase))
        {
            document.Servers = [new OpenApiServer { Url = pathBase }];
        }

        return Task.CompletedTask;
    });
});
builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    var english = CultureInfo.GetCultureInfo("en");
    var italian = CultureInfo.GetCultureInfo("it");
    options.DefaultRequestCulture = new RequestCulture(english);
    options.SupportedCultures = [english, italian];
    options.SupportedUICultures = [english, italian];
    options.RequestCultureProviders = [new AcceptLanguageHeaderRequestCultureProvider()];
    options.ApplyCurrentCultureToResponseHeaders = true;
});

var app = builder.Build();

var pathBaseSetting = app.Configuration["PathBase"];
if (!string.IsNullOrWhiteSpace(pathBaseSetting))
{
    if (!pathBaseSetting.StartsWith('/') || pathBaseSetting.EndsWith('/') || pathBaseSetting.Contains('?') || pathBaseSetting.Contains('#'))
    {
        throw new InvalidOperationException("PathBase must be an absolute path without a trailing slash, query, or fragment.");
    }

    app.UsePathBase(pathBaseSetting);
}

app.UseRequestLocalization();
app.UseExceptionHandler();
app.UseMiddleware<DeviceCookieCsrfMiddleware>();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.UseStatusCodePages(async statusCodeContext =>
{
    var httpContext = statusCodeContext.HttpContext;
    var responseFactory = httpContext.RequestServices.GetRequiredService<IApiErrorResponseFactory>();
    var (code, messageKey) = ApiErrorCodes.FromStatusCode(httpContext.Response.StatusCode);
    var response = responseFactory.Create(httpContext, httpContext.Response.StatusCode, code, messageKey);

    httpContext.Response.ContentType = SirenMediaTypes.Json;
    await SirenJson.SerializeAsync(httpContext.Response.Body, response, httpContext.RequestAborted);
});

app.MapOpenApi().AllowAnonymous();
app.MapControllers();
app.MapHub<MessageHub>(MessageHub.Path, options => options.CloseOnAuthenticationExpiration = true);
app.MapHub<WorkbenchProductHub>(WorkbenchProductHub.Path, options => options.CloseOnAuthenticationExpiration = true);
app.MapHub<HackingPlugHub>(HackingPlugHub.Path, options => options.CloseOnAuthenticationExpiration = true);
app.MapHub<HackingLogHub>(HackingLogHub.Path, options => options.CloseOnAuthenticationExpiration = true);
app.MapHub<PlayerHub>(PlayerHub.Path);
app.MapHealthChecks(
    "/health/ready",
    new HealthCheckOptions
    {
        ResponseWriter = ReadinessResponse.WriteAsync
    }).AllowAnonymous();

if (operatorCommand is not null)
{
    string userName = string.Empty;
    string password = string.Empty;
    string passwordConfirmation = string.Empty;
    string credential = string.Empty;
    try
    {
        // First of all, so nobody types a password for a database that is not ready.
        await app.Services.GetRequiredService<IEventStoreSchema>().PrepareAsync(CancellationToken.None);
        if (Console.IsInputRedirected)
        {
            throw new InvalidOperationException("Administrator setup requires an interactive local console.");
        }

        Console.Write("Administrator account name (3-64 characters, letters/digits first, no special characters): ");
        userName = Console.ReadLine()?.Trim() ?? string.Empty;
        password = ReadOperatorPassword("Password (minimum 12 characters): ");
        passwordConfirmation = ReadOperatorPassword("Confirm password: ");
        if (!string.Equals(password, passwordConfirmation, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The password entries did not match.");
        }

        if (string.IsNullOrWhiteSpace(userName))
        {
            throw new InvalidOperationException("Administrator account name is required.");
        }

        if (password.Length < 12)
        {
            throw new InvalidOperationException("Password must be at least 12 characters long.");
        }

        var provisioningService = app.Services.GetRequiredService<IAdministratorProvisioningService>();
        credential = operatorCommand == "--bootstrap-admin"
            ? await provisioningService.IssueBootstrapCredentialAsync()
            : await provisioningService.IssueRecoveryCredentialAsync();
        var result = operatorCommand == "--bootstrap-admin"
            ? await provisioningService.BootstrapAsync(credential, userName, password)
            : await provisioningService.RecoverAsync(credential, userName, password);
        if (result != AdministratorOperationResult.Succeeded)
        {
            throw new InvalidOperationException($"Administrator operation failed: {result}.");
        }

        Console.WriteLine(operatorCommand == "--bootstrap-admin"
            ? "The first administrator account was created."
            : "The administrator credentials were reset and existing sessions revoked.");
    }
    catch (EventStoreStartException exception)
    {
        await Console.Error.WriteLineAsync(exception.Message);
        return 1;
    }
    finally
    {
        credential = string.Empty;
        password = string.Empty;
        passwordConfirmation = string.Empty;
        userName = string.Empty;
        await app.DisposeAsync();
    }

    return 0;
}

if (isMartenCommand)
{
    if (SchemaCommands.NeedsServer(args[0]))
    {
        try
        {
            await app.Services.GetRequiredService<IEventStoreSchema>()
                .EnsureCommandCanRunAsync(SchemaCommands.ChangesSchema(args), CancellationToken.None);
        }
        catch (EventStoreStartException exception)
        {
            await Console.Error.WriteLineAsync(exception.Message);
            return 1;
        }
    }

    return await app.RunJasperFxCommands(args);
}

// Read before the run, which disposes the services when it ends.
var lifetime = app.Lifetime;
try
{
    await app.RunAsync();
}
catch (OperationCanceledException) when (lifetime.ApplicationStopping.IsCancellationRequested)
{
    // Stopped while it waited for the database server, which is not a failure.
}
catch (EventStoreStartException)
{
    // The event store has logged the reason, and the log shows on the console too.
    return 1;
}

return 0;

static string ReadOperatorPassword(string prompt)
{
    Console.Write(prompt);
    var password = new StringBuilder();
    while (true)
    {
        var key = Console.ReadKey(intercept: true);
        if (key.Key == ConsoleKey.Enter)
        {
            Console.WriteLine();
            return password.ToString();
        }

        if (key.Key == ConsoleKey.Backspace)
        {
            if (password.Length > 0)
            {
                password.Length--;
            }

            continue;
        }

        if (!char.IsControl(key.KeyChar))
        {
            password.Append(key.KeyChar);
        }
    }
}
