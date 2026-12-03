using Microsoft.EntityFrameworkCore;
using CommUnity.Shared.Models;

namespace CommUnity.Api.Data
{
    public class CommUnityDbContext : DbContext
    {
        public CommUnityDbContext(DbContextOptions<CommUnityDbContext> options) : base(options)
        {
        }

        public DbSet<BadgeActivity> BadgeActivities { get; set; }
        public DbSet<CareRequest> CareRequests { get; set; }
        public DbSet<CareRequestComment> CareRequestComments { get; set; }
        public DbSet<Message> Messages { get; set; }
        public DbSet<Report> Reports { get; set; }
        public DbSet<ReportDeletion> ReportDeletions { get; set; }
        public DbSet<ReportVote> ReportVotes { get; set; }
        public DbSet<ReportStatusChange> ReportStatusChanges { get; set; }
        public DbSet<User> Users { get; set; }
        public DbSet<UserSessionRecord> Sessions { get; set; }
        public DbSet<ReportedContent> ReportedContent { get; set; }
        public DbSet<ModerationHistoryEntry> ModerationHistory { get; set; }
        public DbSet<VolunteerTask> VolunteerTasks { get; set; }
        public DbSet<RewardAction> RewardActions { get; set; }
        public DbSet<AppNotification> AppNotifications { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<RewardAction>(entity =>
            {
                entity.Property(action => action.ActionKey).HasMaxLength(120);
                entity.HasIndex(action => new { action.UserId, action.ActionKey }).IsUnique();
                entity.HasOne<User>().WithMany().HasForeignKey(action => action.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<CareRequestComment>(entity =>
            {
                entity.Property(comment => comment.AuthorEmail).HasMaxLength(256);
                entity.Property(comment => comment.Body).HasMaxLength(2000);
                entity.HasIndex(comment => new { comment.CareRequestId, comment.DateCreated });
                entity.HasOne<CareRequest>().WithMany().HasForeignKey(comment => comment.CareRequestId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<BadgeActivity>(entity =>
            {
                entity.HasIndex(activity => new { activity.UserId, activity.Kind });
                entity.HasIndex(activity => new { activity.UserId, activity.Kind, activity.ReportId })
                    .IsUnique()
                    .HasFilter("[ReportId] IS NOT NULL");
                entity.HasOne<User>().WithMany().HasForeignKey(activity => activity.UserId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<Report>()
                .HasIndex(report => report.LastChangedUtcTicks);
            modelBuilder.Entity<ReportDeletion>(entity =>
            {
                entity.HasKey(deletion => deletion.ReportId);
                entity.Property(deletion => deletion.ReportId).ValueGeneratedNever();
                entity.HasIndex(deletion => deletion.DeletedAtUtcTicks);
            });

            modelBuilder.Entity<ReportVote>(entity =>
            {
                entity.HasIndex(vote => new { vote.ReportId, vote.VoterEmail }).IsUnique();
                entity.Property(vote => vote.VoterEmail).HasMaxLength(256);
                entity.HasOne<Report>().WithMany().HasForeignKey(vote => vote.ReportId).OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<ReportStatusChange>(entity =>
            {
                entity.HasIndex(change => change.ReportId);
                entity.Property(change => change.PreviousStatus).HasMaxLength(30);
                entity.Property(change => change.NewStatus).HasMaxLength(30);
                entity.Property(change => change.ChangedByEmail).HasMaxLength(256);
                entity.HasOne<Report>().WithMany().HasForeignKey(change => change.ReportId).OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<UserSessionRecord>(entity =>
            {
                entity.HasKey(session => session.TokenHash);
                entity.Property(session => session.TokenHash).HasMaxLength(64);
                entity.Property(session => session.Email).HasMaxLength(256);
                entity.Property(session => session.Role).HasMaxLength(50);
                entity.HasOne<User>().WithMany().HasForeignKey(session => session.UserId).OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<ReportedContent>(entity =>
            {
                entity.Property(report => report.SubjectType).HasMaxLength(40);
                entity.Property(report => report.Reason).HasMaxLength(120);
                entity.Property(report => report.Details).HasMaxLength(2000);
                entity.Property(report => report.Status).HasMaxLength(20);
                entity.Property(report => report.ResolutionNote).HasMaxLength(1000);
                entity.HasIndex(report => new { report.Status, report.CreatedAtUtc });
            });
            modelBuilder.Entity<ModerationHistoryEntry>(entity =>
            {
                entity.Property(entry => entry.ActorName).HasMaxLength(100);
                entity.Property(entry => entry.Action).HasMaxLength(60);
                entity.Property(entry => entry.Target).HasMaxLength(160);
                entity.Property(entry => entry.Details).HasMaxLength(1000);
                entity.HasIndex(entry => entry.CreatedAtUtc);
            });
            modelBuilder.Entity<VolunteerTask>()
                .Property(task => task.CreatorEmail).HasMaxLength(256);
            modelBuilder.Entity<AppNotification>(entity =>
            {
                entity.Property(n => n.Title).HasMaxLength(200);
                entity.Property(n => n.Description).HasMaxLength(1000);
                entity.Property(n => n.TargetRoute).HasMaxLength(256);
                entity.HasIndex(n => new { n.UserId, n.Timestamp });
            });
        }
    }
}
