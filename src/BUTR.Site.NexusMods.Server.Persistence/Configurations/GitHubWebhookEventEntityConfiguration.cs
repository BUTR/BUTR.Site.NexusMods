using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class GitHubWebhookEventEntityConfiguration : BaseEntityConfiguration<GitHubWebhookEventEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<GitHubWebhookEventEntity> builder)
    {
        builder.Property(x => x.DeliveryId).HasColumnName("delivery_id").ValueGeneratedNever();
        builder.Property(x => x.RepositoryId).HasColumnName("repository_id");
        builder.Property(x => x.RepositoryFullName).HasColumnName("repository_full_name");
        builder.Property(x => x.PullRequestNumber).HasColumnName("pull_request_number");
        builder.Property(x => x.Title).HasColumnName("title");
        builder.Property(x => x.Body).HasColumnName("body").IsRequired(false).UseCompressionMethod("lz4");
        builder.Property(x => x.MergedAt).HasColumnName("merged_at");
        builder.Property(x => x.ReceivedAt).HasColumnName("received_at");
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<int>();
        builder.Property(x => x.Error).HasColumnName("error").IsRequired(false);
        builder.Property(x => x.ProcessedAt).HasColumnName("processed_at").IsRequired(false);
        builder.Property(x => x.Attempts).HasColumnName("attempts");
        builder.ToTable("webhook_event", "github").HasKey(x => x.DeliveryId);

        builder.HasIndex(x => x.Status);

        base.ConfigureModel(builder);
    }
}