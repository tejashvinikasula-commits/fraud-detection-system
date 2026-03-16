namespace FraudDetection.Infrastructure.Persistence;

using FraudDetection.Domain.Entities;
using Microsoft.EntityFrameworkCore;

public class FraudDbContext : DbContext
{
    public FraudDbContext(DbContextOptions<FraudDbContext> options) : base(options) { }

    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AuditEntry>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.CaseId);
            entity.HasIndex(e => e.AccountId);
            entity.HasIndex(e => e.Timestamp);
            entity.Property(e => e.AgentName).HasMaxLength(100);
            entity.Property(e => e.Action).HasMaxLength(200);
            entity.Property(e => e.CorrelationId).HasMaxLength(100);
        });
    }
}
