using DotPlanner.Domain.Enums;

namespace DotPlanner.Domain.Entities;

public sealed record OrganisationMembership(Guid AccountId, OrganisationRole Role, DateTimeOffset JoinedAt);