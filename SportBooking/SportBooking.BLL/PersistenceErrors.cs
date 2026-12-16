using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace SportBooking.BLL;

public static class PersistenceErrors
{
    public static bool IsConflict(Exception error) => error is DbUpdateConcurrencyException ||
        (error is DbUpdateException ? error.InnerException : error) is SqlException { Number: 1205 or 2601 or 2627 };
}
