using Microsoft.EntityFrameworkCore;

namespace Kiswa.Data;

public class AppDb(DbContextOptions<AppDb> options) : DbContext(options)
{
    public DbSet<Charity> Charities => Set<Charity>();
    public DbSet<Store> Stores => Set<Store>();
    public DbSet<Child> Children => Set<Child>();
    public DbSet<NeedItem> Items => Set<NeedItem>();
    public DbSet<Pledge> Pledges => Set<Pledge>();
    public DbSet<Inspection> Inspections => Set<Inspection>();
    public DbSet<Drive> Drives => Set<Drive>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Charity>().HasIndex(c => c.Code).IsUnique();
        b.Entity<Store>().HasIndex(s => s.Code).IsUnique();
        b.Entity<Child>().HasIndex(c => c.Code).IsUnique();
        b.Entity<Pledge>().HasIndex(p => p.Code).IsUnique();
        b.Entity<Pledge>().HasIndex(p => p.Token).IsUnique();
        b.Entity<NeedItem>().HasIndex(i => i.Status);
        b.Entity<NeedItem>().HasOne(i => i.Pledge).WithMany(p => p.Items).HasForeignKey(i => i.PledgeId).OnDelete(DeleteBehavior.SetNull);
        b.Entity<Pledge>().Property(p => p.InvoiceTotal).HasConversion<double?>();
        b.Entity<Child>().Ignore(c => c.Current);
        b.Entity<Drive>().HasIndex(d => new { d.CharityId, d.StartsOn });
        b.Entity<Child>().HasOne(c => c.Drive).WithMany().HasForeignKey(c => c.DriveId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<NeedItem>().HasOne<Drive>().WithMany().HasForeignKey(i => i.DriveId).OnDelete(DeleteBehavior.Restrict);
    }
}
