using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace DigiBallot.Web.Services.Infrastructure;

/// <summary>Recognises SQL Server error numbers so services can show plain messages.</summary>
public static class SqlErrors
{
    public const int ForeignKeyViolation = 547;
    public const int UniqueIndexViolation = 2601;
    public const int UniqueConstraintViolation = 2627;

    public static int? Number(Exception exception) => exception switch
    {
        SqlException sql => sql.Number,
        DbUpdateException { InnerException: SqlException inner } => inner.Number,
        _ when exception.InnerException is not null => Number(exception.InnerException),
        _ => null
    };

    public static bool IsForeignKeyViolation(Exception exception) => Number(exception) == ForeignKeyViolation;

    public static bool IsUniqueViolation(Exception exception) =>
        Number(exception) is UniqueIndexViolation or UniqueConstraintViolation;
}
