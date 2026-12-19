using System;
using System.Linq;
using Eventuras.Domain;
using Microsoft.EntityFrameworkCore;

namespace Eventuras.Infrastructure;

public class ApplicationDbContext : DbContext
{
    public const string RegistrationEventUserIndex = "IX_Registrations_EventInfoId_UserId";

    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
    {
    }

    public DbSet<ApplicationUser> Users { get; set; }
    public DbSet<EventInfo> EventInfos { get; set; }
    public DbSet<Registration> Registrations { get; set; }
    public DbSet<PaymentMethod> PaymentMethods { get; set; }
    public DbSet<Product> Products { get; set; }
    public DbSet<ProductVariant> ProductVariants { get; set; }
    public DbSet<Order> Orders { get; set; }
    public DbSet<OrderLine> OrderLines { get; set; }
    public DbSet<Invoice> Invoices { get; set; }
    public DbSet<Organization> Organizations { get; set; }
    public DbSet<OrganizationMember> OrganizationMembers { get; set; }
    public DbSet<OrganizationMemberRole> OrganizationMemberRoles { get; set; }
    public DbSet<OrganizationHostname> OrganizationHostnames { get; set; }
    public DbSet<Certificate> Certificates { get; set; }

    public DbSet<Notification> Notifications { get; set; }
    public DbSet<NotificationRecipient> NotificationRecipients { get; set; }
    public DbSet<EmailNotification> EmailNotifications { get; set; }
    public DbSet<SmsNotification> SmsNotifications { get; set; }
    public DbSet<NotificationStatistics> NotificationStatistics { get; set; }
    public DbSet<EventCollection> EventCollections { get; set; }
    public DbSet<EventCollectionMapping> EventCollectionMappings { get; set; }
    public DbSet<OrganizationSetting> OrganizationSettings { get; set; }
    public DbSet<OrganizationPaymentMethod> OrganizationPaymentMethods { get; set; }
    public DbSet<BusinessEvent> BusinessEvents { get; set; }
    public DbSet<ProcessingPurpose> ProcessingPurposes { get; set; }
    public DbSet<PurposeDecision> PurposeDecisions { get; set; }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(entity =>
        {
            entity.ToTable("Users");
            entity.HasKey(u => u.Id);
            entity.HasIndex(u => u.NormalizedEmail).HasDatabaseName("EmailIndex");
            entity.HasIndex(u => u.NormalizedUserName).IsUnique().HasDatabaseName("UserNameIndex");
        });

        builder.Entity<OrganizationHostname>()
            .HasKey(o => new { o.OrganizationId, o.Hostname });

        builder.Entity<OrganizationHostname>()
            .HasIndex(o => o.Hostname)
            .HasFilter($@"""{nameof(OrganizationHostname.Active)}"" = true")
            .IsUnique();

        builder.Entity<OrganizationMember>()
            .HasIndex(m => new { m.OrganizationId, m.UserId })
            .IsUnique();

        builder.Entity<OrganizationMemberRole>()
            .HasKey(o => new { o.OrganizationMemberId, o.Role });

        builder.Entity<OrganizationSetting>()
            .HasKey(s => new { s.OrganizationId, s.Name });

        builder.Entity<OrganizationSetting>()
            .HasIndex(s => s.Uuid)
            .IsUnique();

        builder.Entity<OrganizationPaymentMethod>()
            .HasKey(m => new { m.OrganizationUuid, m.Provider });

        builder.Entity<OrganizationPaymentMethod>()
            .HasOne(m => m.Organization)
            .WithMany()
            .HasForeignKey(m => m.OrganizationUuid)
            .HasPrincipalKey(o => o.Uuid)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<OrganizationPaymentMethod>()
            .HasOne(m => m.PaymentMethod)
            .WithMany()
            .HasForeignKey(m => m.Provider);

        builder.Entity<OrganizationPaymentMethod>()
            .HasIndex(m => m.Uuid)
            .IsUnique();

        // One active registration per user and event; cancelled ones are kept as history.
        builder.Entity<Registration>()
            .HasIndex(r => new { r.EventInfoId, r.UserId })
            .IsUnique()
            .HasFilter($@"""{nameof(Registration.Status)}"" <> {(int)Registration.RegistrationStatus.Cancelled}")
            .HasDatabaseName(RegistrationEventUserIndex);

        // Kept explicitly: the partial index above does not serve lookups that include cancelled rows.
        builder.Entity<Registration>()
            .HasIndex(r => r.EventInfoId);

        var eventInfo = builder.Entity<EventInfo>();
        eventInfo.OwnsOne(e => e.Options,
            b1 =>
            {
                b1.OwnsOne(opt => opt.RegistrationPolicy);
                b1.Navigation(opt => opt.RegistrationPolicy).IsRequired();
            });
        eventInfo.Navigation(e => e.Options).IsRequired();

        builder.Entity<EventCollection>()
            .HasMany(c => c.Events)
            .WithMany(e => e.Collections)
            .UsingEntity<EventCollectionMapping>(
                j => j.HasOne(m => m.Event)
                    .WithMany(e => e.CollectionMappings)
                    .OnDelete(DeleteBehavior.Cascade),
                j => j.HasOne(m => m.Collection)
                    .WithMany(c => c.EventMappings)
                    .OnDelete(DeleteBehavior.Cascade));

        builder.Entity<Notification>()
            .HasOne(n => n.Statistics)
            .WithOne(s => s.Notification)
            .HasForeignKey<NotificationStatistics>(s => s.NotificationId);

        builder.Entity<Notification>()
            .HasDiscriminator<NotificationType>(nameof(Notification.Type))
            .HasValue<EmailNotification>(NotificationType.Email)
            .HasValue<EmailNotification>(NotificationType.Email)
            .HasValue<SmsNotification>(NotificationType.Sms);

        builder.Entity<NotificationStatistics>()
            .HasIndex(s => s.NotificationId)
            .IsUnique();

        builder.Entity<NotificationStatistics>()
            .HasIndex(s => s.Uuid)
            .IsUnique();

        builder.Entity<EventInfo>()
            .HasIndex(x => x.Uuid)
            .IsUnique();

        builder.Entity<Organization>()
            .HasAlternateKey(x => x.Uuid);

        builder.Entity<OrganizationMember>()
            .HasIndex(x => x.Uuid)
            .IsUnique();

        builder.Entity<Product>()
            .HasIndex(x => x.Uuid)
            .IsUnique();

        builder.Entity<ProductVariant>()
            .HasIndex(x => x.Uuid)
            .IsUnique();

        builder.Entity<Order>()
            .HasIndex(x => x.Uuid)
            .IsUnique();

        builder.Entity<OrderLine>()
            .HasIndex(x => x.Uuid)
            .IsUnique();

        builder.Entity<Invoice>()
            .HasIndex(x => x.Uuid)
            .IsUnique();

        builder.Entity<Certificate>()
            .HasIndex(x => x.Uuid)
            .IsUnique();

        builder.Entity<Notification>()
            .HasIndex(x => x.Uuid)
            .IsUnique();

        builder.Entity<NotificationRecipient>()
            .HasIndex(x => x.Uuid)
            .IsUnique();

        builder.Entity<EventCollection>()
            .HasIndex(x => x.Uuid)
            .IsUnique();

        builder.Entity<BusinessEvent>(entity =>
        {
            entity.HasIndex(x => x.CreatedAt);
            entity.HasIndex(x => new { x.SubjectType, x.SubjectUuid });
            entity.HasIndex(x => x.OrganizationUuid);
            entity.HasIndex(x => new { x.OrganizationUuid, x.SubjectType, x.SubjectUuid });
            entity.HasIndex(x => x.EventType);
            entity.HasIndex(x => x.ActorUserUuid);

            entity.HasOne<Organization>()
                .WithMany()
                .HasForeignKey(x => x.OrganizationUuid)
                .HasPrincipalKey(o => o.Uuid)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<ProcessingPurpose>(entity =>
        {
            // Lets PurposeDecision reference (Uuid, OrganizationUuid, Code) together,
            // so its denormalized org and code can't drift from the version it points to.
            entity.HasAlternateKey(x => new { x.Uuid, x.OrganizationUuid, x.Code });

            entity.HasIndex(x => new { x.OrganizationUuid, x.Code, x.Version })
                .IsUnique();

            // At most one current (non-retired) version per purpose.
            entity.HasIndex(x => new { x.OrganizationUuid, x.Code })
                .IsUnique()
                .HasFilter($@"""{nameof(ProcessingPurpose.RetiredAt)}"" IS NULL");

            entity.HasOne<Organization>()
                .WithMany()
                .HasForeignKey(x => x.OrganizationUuid)
                .HasPrincipalKey(o => o.Uuid)
                .OnDelete(DeleteBehavior.Restrict);

            // A reservation is not a valid basis for article 9 data, so a special
            // category purpose can only ever be a Consent (1). Enforced here rather than in
            // the service layer: a Reservation written by mistake reads as reasonable in
            // review, and is wrong only for reasons that live outside the code.
            entity.ToTable(t => t.HasCheckConstraint(
                "CK_ProcessingPurposes_SpecialCategoryIsOptIn",
                $@"NOT ""{nameof(ProcessingPurpose.HasSpecialCategoryData)}"" OR ""{nameof(ProcessingPurpose.Kind)}"" = 1"));

            // The enum starts at 1 so an unset Kind (0) is detectable; this makes the
            // database refuse it rather than store a purpose that is neither kind.
            entity.ToTable(t => t.HasCheckConstraint(
                "CK_ProcessingPurposes_Kind",
                $@"""{nameof(ProcessingPurpose.Kind)}"" IN ({(int)ProcessingPurpose.PurposeKind.Consent}, {(int)ProcessingPurpose.PurposeKind.Reservation})"));

            // Same reasoning as Kind: refuse an unset (0) scope.
            entity.ToTable(t => t.HasCheckConstraint(
                "CK_ProcessingPurposes_Scope",
                $@"""{nameof(ProcessingPurpose.Scope)}"" IN ({(int)ProcessingPurpose.PurposeScope.Organization}, {(int)ProcessingPurpose.PurposeScope.Registration})"));
        });

        builder.Entity<PurposeDecision>(entity =>
        {
            // One decision per purpose, split in two because Postgres treats NULLs as
            // distinct: without the filters an organization-wide row could be stored
            // many times over.
            // Named as a pair: the generated name for the second overflows Postgres'
            // 63-char limit and gets truncated, which would hide that the two go together.
            entity.HasIndex(x => new { x.UserId, x.OrganizationUuid, x.Code })
                .IsUnique()
                .HasFilter($@"""{nameof(PurposeDecision.RegistrationUuid)}"" IS NULL")
                .HasDatabaseName("IX_PurposeDecisions_UserId_OrgUuid_Code");

            entity.HasIndex(x => new { x.UserId, x.OrganizationUuid, x.Code, x.RegistrationUuid })
                .IsUnique()
                .HasFilter($@"""{nameof(PurposeDecision.RegistrationUuid)}"" IS NOT NULL")
                .HasDatabaseName("IX_PurposeDecisions_UserId_OrgUuid_Code_RegistrationUuid");

            // Recipient filtering for bulk email: who has denied (reserved against) a purpose.
            entity.HasIndex(x => new { x.OrganizationUuid, x.Code, x.Decision });

            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<Organization>()
                .WithMany()
                .HasForeignKey(x => x.OrganizationUuid)
                .HasPrincipalKey(o => o.Uuid)
                .OnDelete(DeleteBehavior.Restrict);

            // Cascade, unlike the other FKs here: a decision scoped to a registration
            // has no meaning once that registration is gone, and Restrict would block
            // deleting it. Referenced by Uuid, like the organization above.
            // Makes Registration.Uuid an alternate key, which is what keeps it unique —
            // so Registration carries no separate unique index on it, like Organization.Uuid.
            entity.HasOne<Registration>()
                .WithMany()
                .HasForeignKey(x => x.RegistrationUuid)
                .HasPrincipalKey(r => r.Uuid)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne<ProcessingPurpose>()
                .WithMany()
                .HasForeignKey(x => new { x.ProcessingPurposeUuid, x.OrganizationUuid, x.Code })
                .HasPrincipalKey(p => new { p.Uuid, p.OrganizationUuid, p.Code })
                // The generated name overflows Postgres' 63-char identifier limit.
                .HasConstraintName("FK_PurposeDecisions_ProcessingPurposes")
                .OnDelete(DeleteBehavior.Restrict);

            // As with Kind: an unset Decision (0) is neither Allowed nor Denied, so the
            // effective-decision logic would have nothing to read. Refuse it here.
            entity.ToTable(t => t.HasCheckConstraint(
                "CK_PurposeDecisions_Decision",
                $@"""{nameof(PurposeDecision.Decision)}"" IN ({(int)PurposeDecision.DecisionValue.Allowed}, {(int)PurposeDecision.DecisionValue.Denied})"));
        });
    }

    public void DetachAllEntities()
    {
        var changedEntriesCopy = ChangeTracker.Entries()
            .Where(e => e.State != EntityState.Detached);
        foreach (var entity in changedEntriesCopy)
        {
            Entry(entity.Entity).State = EntityState.Detached;
        }
    }
}
