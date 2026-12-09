using BUTR.Site.NexusMods.Application.CrashReport.Commands.ResolveCrashReportGroup;
using BUTR.Site.NexusMods.Application.CrashReport.Commands.UpdateCrashReport;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Server.Tests.CrashReport;

public sealed class CrashReportFeedbackValidatorTests
{
    private static readonly CrashReportId ReportId = CrashReportId.From(Guid.Parse("0190a1b2-0000-7000-8000-000000000001"));

    [Fact]
    public void UpdateCrashReport_AcceptsCommentUpToTheCap()
    {
        var command = new UpdateCrashReportCommand(ReportId, CrashReportStatus.New, new string('x', UpdateCrashReportCommandValidator.MaxCommentLength));
        Assert.True(new UpdateCrashReportCommandValidator().Validate(command).IsValid);
        Assert.True(new UpdateCrashReportCommandValidator().Validate(command with { Comment = null }).IsValid);
    }

    [Fact]
    public void UpdateCrashReport_RejectsOversizedComment()
    {
        var command = new UpdateCrashReportCommand(ReportId, CrashReportStatus.New, new string('x', 2 * 1024 * 1024));
        Assert.False(new UpdateCrashReportCommandValidator().Validate(command).IsValid);
    }

    [Theory]
    [InlineData("8M4SFHDNM7GXR", true)]
    [InlineData("", true)]
    [InlineData("8M4SFHDNM7GXR'--", false)]
    [InlineData("8M4S FHDNM7GXR", false)]
    public void ResolveGroup_ValidatesFingerprintShape(string fingerprint, bool valid)
    {
        var command = new ResolveCrashReportGroupCommand(fingerprint, CrashReportFingerprintStatus.Fixed, null);
        Assert.Equal(valid, new ResolveCrashReportGroupCommandValidator().Validate(command).IsValid);
    }

    [Fact]
    public void ResolveGroup_RejectsOversizedFingerprintAndComment()
    {
        var validator = new ResolveCrashReportGroupCommandValidator();
        Assert.False(validator.Validate(new ResolveCrashReportGroupCommand(new string('A', 3000), null, null)).IsValid);
        Assert.False(validator.Validate(new ResolveCrashReportGroupCommand("8M4SFHDNM7GXR", null, new string('x', 4001))).IsValid);
    }
}
