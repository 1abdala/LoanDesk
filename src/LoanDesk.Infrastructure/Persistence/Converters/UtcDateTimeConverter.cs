using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace LoanDesk.Infrastructure.Persistence.Converters;

/// <summary>
/// SQL Server's datetime2 does not store DateTimeKind, so values come back as
/// "Unspecified". This converter marks them as UTC on the way out of the database.
/// </summary>
public sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    toDatabase => toDatabase,
    fromDatabase => DateTime.SpecifyKind(fromDatabase, DateTimeKind.Utc));
