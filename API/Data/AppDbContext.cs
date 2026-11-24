using API.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using MassTransit;

namespace API.Data;

public class AppDbContext : IdentityDbContext<AppUser>
{
    public AppDbContext(DbContextOptions options) : base(options)
    {

    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<AdminUserSummary>(entity =>
        {
            entity.HasNoKey();
            entity.ToView("vw_AdminUserSummary");
        });

        // 1. Enforce Unique Constraint for UI Idempotency (CRITICAL)
        modelBuilder.Entity<IdempotentRequest>()
            .HasIndex(x => x.IdempotencyKey)
            .IsUnique();

        // 2. Enforce Unique Constraint for SSLCommerz Webhook Idempotency (CRITICAL)
        modelBuilder.Entity<ProcessedWebhook>()
            .HasIndex(x => x.TranId)
            .IsUnique();

        //Add MassTransit Outbox tables
        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();

        // Ensure TicketNumber is unique and indexed for fast admin lookups
        modelBuilder.Entity<SupportTicket>()
            .HasIndex(t => t.TicketNumber)
            .IsUnique();

        modelBuilder.Entity<DemoVideo>(b =>
        {
            b.Property(x => x.Title).HasMaxLength(300);
            b.Property(x => x.Description).HasMaxLength(5000);
            b.Property(x => x.YouTubeVideoId).HasMaxLength(11);
            b.HasIndex(x => new { x.IsPublished, x.DisplayOrder });
        });

        // Existing PaymentTransaction Configuration
        modelBuilder.Entity<PaymentTransaction>(b =>
        {
            b.HasKey(x => x.Id);

            b.HasOne<AppUser>()
             .WithMany()
             .HasForeignKey(x => x.UserId)
             .OnDelete(DeleteBehavior.Cascade);

            // One-to-One: PaymentTransaction <-> RefundTicket
            b.HasOne(x => x.RefundTicket)
             .WithOne(rt => rt.Transaction)
             .HasForeignKey<RefundTicket>(rt => rt.PaymentTransactionId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        // RefundTicket Configuration
        modelBuilder.Entity<RefundTicket>(b =>
        {
            b.HasKey(x => x.Id);

            // Links the refund requester to AppUser
            b.HasOne<AppUser>()
             .WithMany()
             .HasForeignKey(x => x.UserId)
             .OnDelete(DeleteBehavior.Restrict);

            // Optional: link to the admin who resolved the ticket
            b.HasOne<AppUser>()
             .WithMany()
             .HasForeignKey(x => x.ResolvedByAdminId)
             .OnDelete(DeleteBehavior.Restrict)
             .IsRequired(false);
        });

        modelBuilder.Entity<UserLoginHistory>(b =>
        {
            b.HasKey(x => x.Id);

            b.HasOne(x => x.User)
             .WithMany()
             .HasForeignKey(x => x.UserId)
             .OnDelete(DeleteBehavior.Cascade);

            b.HasIndex(x => new { x.UserId, x.IpAddress });
            b.HasIndex(x => new { x.UserId, x.UserAgent });
        });

        // Seed identity roles with fixed ConcurrencyStamp values to ensure deterministic model snapshots
        modelBuilder.Entity<IdentityRole>().HasData(
            new IdentityRole { Id = "member-id", Name = "Member", NormalizedName = "MEMBER", ConcurrencyStamp = "7869df4d-11d4-4314-989d-8702c4418c70" },
            new IdentityRole { Id = "admin-id", Name = "Admin", NormalizedName = "ADMIN", ConcurrencyStamp = "a5a76185-8012-4991-a7c9-16feb9f8077c" },
            new IdentityRole { Id = "moderator-id", Name = "Moderator", NormalizedName = "MODERATOR", ConcurrencyStamp = "2eca1292-f3cf-4d84-886d-57ebfc081e53" }
        ); 

        modelBuilder.Entity<Message>()
            .HasOne(m => m.Sender)
            .WithMany(s => s.MessagesSent)
            .HasForeignKey(m => m.SenderId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Message>()
            .HasOne(m => m.Recipient)
            .WithMany(r => r.MessagesReceived)
            .HasForeignKey(m => m.RecipientId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<MemberLike>()
            .HasKey(k => new { k.SourceMemberId, k.TargetMemberId });

        modelBuilder.Entity<MemberLike>()
            .HasOne(s => s.SourceMember)
            .WithMany(l => l.LikedMembers)
            .HasForeignKey(s => s.SourceMemberId)
            .OnDelete(DeleteBehavior.Cascade);    

        modelBuilder.Entity<MemberLike>()
            .HasOne(t => t.TargetMember)
            .WithMany(l => l.LikedByMembers)
            .HasForeignKey(t => t.TargetMemberId)
            .OnDelete(DeleteBehavior.NoAction);

        var dateTimeConverter = new ValueConverter<DateTime, DateTime>(
            v => v.ToUniversalTime(),
            v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

         var nullableDateTimeConverter = new ValueConverter<DateTime?, DateTime?>(
            v => v.HasValue ? v.Value.ToUniversalTime() : null,
            v => v.HasValue ?  DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : null);    

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entityType.GetProperties())
            {
                if (property.ClrType == typeof(DateTime))
                {
                    property.SetValueConverter(dateTimeConverter);
                }
                else if (property.ClrType == typeof(DateTime?))
                {
                    property.SetValueConverter(nullableDateTimeConverter);
                }
            }
        }

        modelBuilder.Entity<AppUser>()
            .HasOne(a => a.Member)
            .WithOne(m => m.User)
            .HasForeignKey<Member>(m => m.Id)
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);
    }


    public DbSet<Member> Members { get; set; }
    public DbSet<Photo> Photos { get; set; }
    public DbSet<MemberLike> Likes { get; set; }
    public DbSet<Message> Messages { get; set; }
    public DbSet<Group> Groups { get; set; }
    public DbSet<Connection> Connections { get; set; }
    public DbSet<PaymentTransaction> PaymentTransactions { get; set; }

    public DbSet<UserLoginHistory> UserLoginHistories => Set<UserLoginHistory>();
    public DbSet<SupportTicket> SupportTickets { get; set; }
    public DbSet<RefundTicket> RefundTickets { get; set; }
    public DbSet<DemoVideo> DemoVideos { get; set; }
    public DbSet<ProcessedWebhook> ProcessedWebhooks { get; set; } = null!;
    public DbSet<OtpRecord> OtpRecords { get; set; }
    public DbSet<OtpRateLimit> OtpRateLimits { get; set; }
    public DbSet<AdminUserSummary> AdminUserSummaries { get; set; }
    public DbSet<IdempotentRequest> IdempotentRequests { get; set; } = null!; //for payment and other why double click will create issues
}