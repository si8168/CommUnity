using Microsoft.EntityFrameworkCore;
using CommUnity.Shared.Models;

namespace CommUnity.Api.Data
{
    public class CommUnityDbContext : DbContext
    {
        public CommUnityDbContext(DbContextOptions<CommUnityDbContext> options) : base(options)
        {
        }

        public DbSet<CareRequest> CareRequests { get; set; }
        public DbSet<Message> Messages { get; set; }
        public DbSet<Report> Reports { get; set; }
        public DbSet<User> Users { get; set; }
        public DbSet<UserSessionRecord> Sessions { get; set; }
        public DbSet<VolunteerTask> VolunteerTasks { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<UserSessionRecord>(entity =>
            {
                entity.HasKey(session => session.TokenHash);
                entity.Property(session => session.TokenHash).HasMaxLength(64);
                entity.Property(session => session.Email).HasMaxLength(256);
                entity.Property(session => session.Role).HasMaxLength(50);
                entity.HasOne<User>().WithMany().HasForeignKey(session => session.UserId).OnDelete(DeleteBehavior.Cascade);
            });
        }
    }
}
