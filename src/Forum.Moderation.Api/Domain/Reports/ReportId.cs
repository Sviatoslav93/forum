using Forum.BuildingBlocks.Domain;

namespace Forum.Moderation.Api.Domain.Reports;

public readonly record struct ReportId(Guid Value) : IStronglyTypedId<ReportId>
{
    public static ReportId New() => new(Guid.CreateVersion7());

    public static ReportId From(Guid value) => new(value);
}
