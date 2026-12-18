using Microsoft.EntityFrameworkCore;
using PUPaperTracker.Models;

namespace PUPaperTracker.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Proposal> Proposals => Set<Proposal>();
    public DbSet<SimilarityMatch> SimilarityMatches => Set<SimilarityMatch>();
    public DbSet<ArchivePaper> ArchivePapers => Set<ArchivePaper>();
    public DbSet<AppSetting> Settings => Set<AppSetting>();
    public DbSet<EmailOtp> EmailOtps => Set<EmailOtp>();
    public DbSet<ProposalNotification> ProposalNotifications => Set<ProposalNotification>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        // Enforce account identity uniqueness in SQL Server as well as in the controller checks.
        b.Entity<User>().Property(u => u.Email).HasMaxLength(256).IsRequired();
        b.Entity<User>().Property(u => u.IdNumber).HasMaxLength(20).IsRequired();
        b.Entity<User>().HasIndex(u => u.Email).IsUnique();
        b.Entity<User>().HasIndex(u => u.IdNumber).IsUnique();

        // One outstanding verification record per email address.
        b.Entity<EmailOtp>().Property(o => o.Email).HasMaxLength(256).IsRequired();
        b.Entity<EmailOtp>().HasIndex(o => o.Email).IsUnique();

        // Support the main student/adviser proposal lists and notification inbox queries.
        b.Entity<Proposal>().HasIndex(p => new { p.StudentId, p.SubmittedAt });
        b.Entity<Proposal>().HasIndex(p => new { p.FacultyId, p.AdviserStatus, p.SubmittedAt });
        b.Entity<SimilarityMatch>().HasIndex(m => m.ProposalId);
        b.Entity<ProposalNotification>().HasIndex(n => new { n.RecipientUserId, n.IsRead, n.CreatedAt });
        b.Entity<ArchivePaper>().HasIndex(a => new { a.IsDeleted, a.ProposalId });

        // Proposal points to User twice (the student who wrote it and the chosen adviser)
        b.Entity<Proposal>()
            .HasOne(p => p.Student).WithMany().HasForeignKey(p => p.StudentId)
            .OnDelete(DeleteBehavior.Cascade);
        // A proposal can have several co-authors (other students).
        // The link to a user does not cascade: the admin delete code removes a user's co-author links itself.
        b.Entity<Proposal>()
            .HasMany(p => p.CoAuthors).WithMany()
            .UsingEntity<Dictionary<string, object>>(
                "ProposalCoAuthors",
                toUser => toUser.HasOne<User>().WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.NoAction),
                toProposal => toProposal.HasOne<Proposal>().WithMany().HasForeignKey("ProposalId").OnDelete(DeleteBehavior.Cascade));
        b.Entity<Proposal>()
            .HasOne(p => p.Faculty).WithMany().HasForeignKey(p => p.FacultyId)
            .OnDelete(DeleteBehavior.Restrict);

        b.Entity<ProposalNotification>()
            .HasOne<User>().WithMany().HasForeignKey(n => n.RecipientUserId)
            // Avoid a second cascade path from User through Proposal to notifications.
            // Permanent user deletion explicitly removes that user's notifications.
            .OnDelete(DeleteBehavior.NoAction);
        b.Entity<ProposalNotification>()
            .HasOne<Proposal>().WithMany().HasForeignKey(n => n.ProposalId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
