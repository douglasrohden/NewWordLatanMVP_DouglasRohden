using Microsoft.EntityFrameworkCore;

namespace Horizonte.Api.Data;

public class HorizonteDbContext(DbContextOptions<HorizonteDbContext> options) : DbContext(options)
{
}
