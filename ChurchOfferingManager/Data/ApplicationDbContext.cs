
using ChurchOfferingManager.Models;
using Microsoft.EntityFrameworkCore;

namespace ChurchOfferingManager.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<OfferingEntry> OfferingEntries => Set<OfferingEntry>();
}
