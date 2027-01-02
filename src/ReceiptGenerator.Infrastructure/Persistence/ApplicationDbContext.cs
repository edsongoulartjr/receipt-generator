using Microsoft.EntityFrameworkCore;
using ReceiptGenerator.Domain.Entities;

namespace ReceiptGenerator.Infrastructure.Persistence;

public sealed class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
    {
    }

    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Client> Clients => Set<Client>();
    public DbSet<Receipt> Receipts => Set<Receipt>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Organization>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(200).IsRequired();
            entity.Property(x => x.LegalName).HasMaxLength(300);
            entity.Property(x => x.TaxId).HasMaxLength(50);
            entity.Property(x => x.Phone).HasMaxLength(50);
            entity.Property(x => x.Email).HasMaxLength(200);
            entity.Property(x => x.City).HasMaxLength(100);
            entity.Property(x => x.LogoResource).HasMaxLength(100);
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasOne(x => x.Organization)
                .WithMany()
                .HasForeignKey(x => x.OrganizationId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => x.OrganizationId);
            entity.Property(x => x.Username).HasMaxLength(100).IsRequired();
            entity.Property(x => x.PasswordHash).HasMaxLength(500).IsRequired();
            entity.Property(x => x.FullName).HasMaxLength(200).IsRequired().HasDefaultValue(string.Empty);
            entity.Property(x => x.Role).HasMaxLength(50).IsRequired();
            entity.Property(x => x.IsActive).IsRequired();
            entity.Property(x => x.Phone).HasMaxLength(50);
            entity.Property(x => x.Email).HasMaxLength(200);
            entity.Property(x => x.UpdatedAt);
            entity.Property(x => x.RefreshTokenHash).HasMaxLength(64);
            entity.Property(x => x.RefreshTokenExpiry);
            entity.HasIndex(x => x.Username).IsUnique();
        });

        modelBuilder.Entity<Client>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Address).HasMaxLength(500).IsRequired();
            entity.Property(x => x.TaxId).HasMaxLength(50).IsRequired();
            entity.Property(x => x.ZipCode).HasMaxLength(9);
            entity.Property(x => x.Street).HasMaxLength(300);
            entity.Property(x => x.Number).HasMaxLength(20);
            entity.Property(x => x.Complement).HasMaxLength(100);
            entity.Property(x => x.Neighborhood).HasMaxLength(100);
            entity.Property(x => x.City).HasMaxLength(100);
            entity.Property(x => x.State).HasMaxLength(2);
            entity.HasOne(x => x.User)
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Receipt>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Description).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.Amount).HasPrecision(18, 2).IsRequired();
            entity.Property(x => x.ServiceDates).HasMaxLength(100);
            entity.Property(x => x.ServiceStartDate).HasColumnType("date");
            entity.Property(x => x.ServiceEndDate).HasColumnType("date");
            entity.Property(x => x.IssuerName).HasMaxLength(200);
            entity.Property(x => x.IssuerPhone).HasMaxLength(50);
            entity.Property(x => x.IssuerEmail).HasMaxLength(200);
            entity.Property(x => x.DriverName).HasMaxLength(200);
            entity.Property(x => x.PayerTaxId).HasMaxLength(18);
            entity.Property(x => x.CancelledAt);
            entity.Property(x => x.CancelReason).HasMaxLength(500);
            entity.HasOne(x => x.Client)
                .WithMany()
                .HasForeignKey(x => x.ClientId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired(false);
            entity.HasOne(x => x.User)
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.UserId, x.Date })
                .HasDatabaseName("ix_receipts_userid_date")
                .IsDescending(false, true);
            entity.HasIndex(x => new { x.UserId, x.RequestId })
                .HasDatabaseName("ix_receipts_userid_requestid")
                .IsUnique();
        });
    }
}
