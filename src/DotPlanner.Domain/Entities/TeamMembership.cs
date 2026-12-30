using DotPlanner.Domain.Enums;

namespace DotPlanner.Domain.Entities;

public sealed record TeamMembership(Guid AccountId, TeamRole Role, DateTimeOffset JoinedAt);