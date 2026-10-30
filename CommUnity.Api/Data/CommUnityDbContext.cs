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
        public DbSet<VolunteerTask> VolunteerTasks { get; set; }
    }
}