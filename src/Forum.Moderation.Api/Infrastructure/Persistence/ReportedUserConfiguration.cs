using Forum.Moderation.Api.Domain;
using Forum.Moderation.Api.Domain.Reports;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Forum.Moderation.Api.Infrastructure.Persistence;

internal sealed class ReportedUserConfiguration : IEntityTypeConfiguration<ReportedUser>
{
    /// <summary>
    /// The optimistic concurrency token: <see cref="ReportedUsers"/> bumps it on every save, so two reports
    /// about the same user saved at once can't both win. It lives here, not in the domain model.
    /// </summary>
    public const string Version = "Version";

    public void Configure(EntityTypeBuilder<ReportedUser> builder)
    {
        builder.ToTable("reported_users");
        builder.HasKey(u => u.Id);

        builder
            .Property(u => u.Id)
            .HasColumnName("id")
            .HasConversion(id => id.Value, value => UserId.From(value))
            .ValueGeneratedNever();

        builder.Property(u => u.ThresholdReachedAt).HasColumnName("threshold_reached_at");
        builder.Property<int>(Version).HasColumnName("version").IsConcurrencyToken();

        builder.HasMany(u => u.Reports).WithOne().HasForeignKey(ReportConfiguration.ReportedUserId).IsRequired();
        builder.Navigation(u => u.Reports).HasField("_reports").UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(u => u.ValidReporterCount);
        builder.Ignore(u => u.DomainEvents);
    }
}

internal sealed class ReportConfiguration : IEntityTypeConfiguration<Report>
{
    public const string ReportedUserId = "ReportedUserId";

    public void Configure(EntityTypeBuilder<Report> builder)
    {
        builder.ToTable("reports");
        builder.HasKey(r => r.Id);

        builder
            .Property(r => r.Id)
            .HasColumnName("id")
            .HasConversion(id => id.Value, value => ReportId.From(value))
            .ValueGeneratedNever();

        builder
            .Property<UserId>(ReportedUserId)
            .HasColumnName("reported_user_id")
            .HasConversion(id => id.Value, value => UserId.From(value));

        builder
            .Property(r => r.ReporterId)
            .HasColumnName("reporter_id")
            .HasConversion(id => id.Value, value => UserId.From(value));

        builder
            .Property(r => r.PostId)
            .HasColumnName("post_id")
            .HasConversion(id => id.Value, value => PostId.From(value));

        builder.ComplexProperty(
            r => r.Reason,
            reason =>
            {
                reason
                    .Property(x => x.Category)
                    .HasColumnName("reason_category")
                    .HasConversion<string>()
                    .HasMaxLength(20);
                reason.Property(x => x.Text).HasColumnName("reason_text").HasMaxLength(Reason.MaxTextLength);
            }
        );

        builder.Property(r => r.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);

        // Null while the report is pending, or when assessment is off.
        builder.ComplexProperty(
            r => r.Assessment,
            assessment =>
            {
                assessment.Property(x => x.Violates).HasColumnName("assessment_violates");
                assessment.Property(x => x.RuleId).HasColumnName("assessment_rule_id").HasMaxLength(10);
                assessment
                    .Property(x => x.Rationale)
                    .HasColumnName("assessment_rationale")
                    .HasMaxLength(Assessment.MaxRationaleLength);
                assessment.Property(x => x.RulesVersion).HasColumnName("assessment_rules_version").HasMaxLength(20);
                assessment.Property(x => x.AssessedAt).HasColumnName("assessed_at");
            }
        );
        builder.Property(r => r.SubmittedAt).HasColumnName("submitted_at");

        // The rule "one report per reporter and reported user", once more in the database: whatever the
        // application does, a duplicate can't be stored.
        builder.HasIndex(ReportedUserId, nameof(Report.ReporterId)).IsUnique();

        // The reports a user submitted (their account page): the index above leads with the reported user.
        builder.HasIndex(r => r.ReporterId);
    }
}
