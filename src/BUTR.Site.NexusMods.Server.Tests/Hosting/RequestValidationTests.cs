using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Server.Utils.RequestValidation;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Formatters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using System.Data.Common;
using System.Text;

namespace BUTR.Site.NexusMods.Server.Tests.Hosting;

/// <summary>
/// Malformed client input (a NUL in a string, a missing value object, a constraint the database enforces) is a
/// 4xx, never an unhandled 500.
/// </summary>
public sealed class RequestValidationTests
{
    public sealed record Payload(string Name, IntegrationUserId ExternalId);

    public sealed record Command(AppUserId UserId, ApplicationRole? Role);

    private static bool ContainsNulEscape(string json, int chunk = int.MaxValue)
    {
        var stream = new NulEscapeDetectingStream(Stream.Null);
        var bytes = Encoding.UTF8.GetBytes(json);
        try
        {
            for (var i = 0; i < bytes.Length; i += chunk)
                stream.Scan(bytes.AsSpan(i, Math.Min(chunk, bytes.Length - i)));
            return false;
        }
        catch (NulCharacterInJsonException)
        {
            return true;
        }
    }

    [Theory]
    [InlineData(@"{""name"":""a\u0000b""}", true)]
    [InlineData(@"{""name"":""\u0000""}", true)]
    [InlineData(@"{""name"":""a\\\u0000""}", true)]
    [InlineData(@"{""name"":""a\\u0000""}", false)]
    [InlineData(@"{""name"":""a\u00001""}", true)]
    [InlineData(@"{""name"":""a\u0001""}", false)]
    [InlineData(@"{""name"":""aA""}", false)]
    [InlineData(@"{""name"":""u0000""}", false)]
    public void Scanner_FindsOnlyRealNulEscapes(string json, bool expected)
    {
        Assert.Equal(expected, ContainsNulEscape(json));
        Assert.Equal(expected, ContainsNulEscape(json, chunk: 1));
    }

    private static async Task<(InputFormatterResult Result, ModelStateDictionary ModelState)> ReadAsync(string json)
    {
        var inner = new SystemTextJsonInputFormatter(new JsonOptions(), NullLogger<SystemTextJsonInputFormatter>.Instance);
        var formatter = new NulRejectingInputFormatter(inner);

        var httpContext = new DefaultHttpContext();
        httpContext.Request.ContentType = "application/json";
        httpContext.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(json));

        var modelState = new ModelStateDictionary();
        var metadata = new EmptyModelMetadataProvider().GetMetadataForType(typeof(Payload));
        var context = new InputFormatterContext(httpContext, "payload", modelState, metadata, (stream, encoding) => new StreamReader(stream, encoding));

        return (await formatter.ReadAsync(context), modelState);
    }

    [Fact]
    public async Task Formatter_RejectsNulInPlainAndValueObjectStrings()
    {
        var (plain, plainState) = await ReadAsync(@"{""name"":""a\u0000"",""externalId"":""1""}");
        Assert.True(plain.HasError);
        Assert.Contains(plainState["payload"]!.Errors, e => e.ErrorMessage == NulRejectingInputFormatter.Message);

        var (vogen, _) = await ReadAsync(@"{""name"":""a"",""externalId"":""1\u0000""}");
        Assert.True(vogen.HasError);
    }

    [Fact]
    public async Task Formatter_PassesOrdinaryBodies()
    {
        var (result, modelState) = await ReadAsync(@"{""name"":""a\\u0000"",""externalId"":""42""}");

        Assert.False(result.HasError);
        Assert.True(modelState.IsValid);
        var payload = Assert.IsType<Payload>(result.Model);
        Assert.Equal(@"a\u0000", payload.Name);
        Assert.Equal(IntegrationUserId.From("42"), payload.ExternalId);
    }

    private static IEnumerable<ModelValidationResult> ValidateProperty(string property, object? model)
    {
        var provider = new EmptyModelMetadataProvider();
        var metadata = provider.GetMetadataForProperty(typeof(Command), property);
        var validatorProvider = new UninitializedValueObjectValidatorProvider();

        var providerContext = new ModelValidatorProviderContext(metadata, new List<ValidatorItem>());
        validatorProvider.CreateValidators(providerContext);

        var actionContext = new ActionContext(new DefaultHttpContext(), new RouteData(), new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor());
        return providerContext.Results
            .Select(x => x.Validator)
            .OfType<IModelValidator>()
            .SelectMany(x => x.Validate(new ModelValidationContext(actionContext, metadata, provider, container: null, model)))
            .ToList();
    }

    // What a body of {} binds to: the value object is left uninitialized.
    private static Command EmptyBody() => System.Text.Json.JsonSerializer.Deserialize<Command>("{}")!;

    [Fact]
    public void ValueObjectValidator_ReportsAnUninitializedProperty()
    {
        var results = ValidateProperty(nameof(Command.UserId), EmptyBody().UserId);

        var result = Assert.Single(results);
        Assert.Contains("UserId", result.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ValueObjectValidator_AcceptsInitializedAndNullableProperties()
    {
        Assert.Empty(ValidateProperty(nameof(Command.UserId), AppUserId.From(Guid.NewGuid())));
        Assert.Empty(ValidateProperty(nameof(Command.Role), null));
    }

    private static ModelStateDictionary ValidateWithMvc(object model)
    {
        var services = new ServiceCollection()
            .AddLogging()
            .AddMvcCore(o => o.ModelValidatorProviders.Add(new UninitializedValueObjectValidatorProvider()))
            .Services
            .BuildServiceProvider();
        var validator = services.GetRequiredService<IObjectModelValidator>();

        var actionContext = new ActionContext(new DefaultHttpContext { RequestServices = services }, new RouteData(), new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor());
        validator.Validate(actionContext, validationState: null, prefix: string.Empty, model);
        return actionContext.ModelState;
    }

    [Fact]
    public void ValueObjectValidator_RunsInTheMvcPipelineForRecordBodies()
    {
        var invalid = ValidateWithMvc(EmptyBody());
        Assert.False(invalid.IsValid);
        Assert.Contains(invalid.Values.SelectMany(x => x.Errors), e => e.ErrorMessage.Contains("UserId", StringComparison.Ordinal));

        Assert.True(ValidateWithMvc(new Command(AppUserId.From(Guid.NewGuid()), null)).IsValid);
    }

    [Fact]
    public void ValueObjectValidator_OnlyTargetsVogenTypes()
    {
        Assert.NotNull(UninitializedValueObjectValidatorProvider.IsInitializedMethod(typeof(AppUserId)));
        Assert.NotNull(UninitializedValueObjectValidatorProvider.IsInitializedMethod(typeof(IntegrationUserId)));
        Assert.Null(UninitializedValueObjectValidatorProvider.IsInitializedMethod(typeof(Guid)));
        Assert.Null(UninitializedValueObjectValidatorProvider.IsInitializedMethod(typeof(ApplicationRole?)));
    }

    private sealed class FakeDbException : DbException
    {
        private readonly string _sqlState;

        public FakeDbException(string sqlState) : base("db") => _sqlState = sqlState;

        public override string SqlState => _sqlState;
    }

    [Fact]
    public void KnownExceptions_MapConstraintViolations()
    {
        Assert.IsType<ConflictException>(KnownExceptions.ToDomainException(new DbUpdateException("x", new FakeDbException(KnownExceptions.UniqueViolation))));
        Assert.IsType<InvalidInputException>(KnownExceptions.ToDomainException(new DbUpdateException("x", new FakeDbException(KnownExceptions.CheckViolation))));
        Assert.IsType<InvalidInputException>(KnownExceptions.ToDomainException(new FakeDbException(KnownExceptions.StringDataRightTruncation)));
        Assert.IsType<InvalidInputException>(KnownExceptions.ToDomainException(new FakeDbException(KnownExceptions.CharacterNotInRepertoire)));
        Assert.Null(KnownExceptions.ToDomainException(new FakeDbException("40001")));
        Assert.Null(KnownExceptions.ToDomainException(new InvalidOperationException()));
    }

    [Fact]
    public void KnownExceptions_MapUninitializedValueObject()
    {
        var uninitialized = EmptyBody().UserId;
        var thrown = Record.Exception(() => uninitialized.Value);

        var mapped = Assert.IsType<InvalidInputException>(KnownExceptions.ToDomainException(thrown!));
        Assert.Equal("A required value is missing.", mapped.Message);
    }

    [Fact]
    public void StatusCodes_ForConflictAndThrottle()
    {
        Assert.Equal(StatusCodes.Status409Conflict, ExceptionToProblemDetails.StatusCodeFor(new ConflictException("x")));
        Assert.Equal(StatusCodes.Status429TooManyRequests, ExceptionToProblemDetails.StatusCodeFor(new TooManyRequestsException("x", TimeSpan.FromSeconds(5))));
        Assert.Equal(StatusCodes.Status400BadRequest, ExceptionToProblemDetails.StatusCodeFor(new InvalidInputException("x")));
    }
}
