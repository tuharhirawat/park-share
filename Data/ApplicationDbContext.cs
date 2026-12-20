using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Models;

namespace ParkMitra_BE.Data;

public partial class ApplicationDbContext : DbContext
{
    public ApplicationDbContext()
    {
    }

    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<user_auth_provider> user_auth_providers { get; set; }

    public virtual DbSet<booking> bookings { get; set; }

    public virtual DbSet<contact_message> contact_messages { get; set; }

    public virtual DbSet<host> hosts { get; set; }

    public virtual DbSet<host_payout> host_payouts { get; set; }

    public virtual DbSet<parking_slot> parking_slots { get; set; }

    public virtual DbSet<parking_space> parking_spaces { get; set; }

    public virtual DbSet<parking_space_update_request> parking_space_update_requests { get; set; }

    public virtual DbSet<payment> payments { get; set; }

    public virtual DbSet<profile> profiles { get; set; }

    public virtual DbSet<review> reviews { get; set; }

    public virtual DbSet<user_role> user_roles { get; set; }

    public virtual DbSet<user_status_history> user_status_histories { get; set; }

    public virtual DbSet<vehicle> vehicles { get; set; }

    public virtual DbSet<space_latest_review> space_latest_reviews { get; set; }

    public virtual DbSet<space_reviewer_summary> space_reviewers_summary { get; set; }

    public virtual DbSet<host_space_review_summary> host_space_review_summaries { get; set; }

    public virtual DbSet<city> cities { get; set; }

    public virtual DbSet<state> states { get; set; }

    public virtual DbSet<verification_checklist_item> verification_checklist_items { get; set; }

    public virtual DbSet<parking_space_verification_item> parking_space_verification_items { get; set; }

    public virtual DbSet<banner> banners { get; set; }

    public virtual DbSet<pricing_setting> pricing_settings { get; set; }

    public virtual DbSet<company_setting> company_settings { get; set; }

    public virtual DbSet<host_settlement> host_settlements { get; set; }

    public virtual DbSet<host_settlement_item> host_settlement_items { get; set; }

    public virtual DbSet<host_payout_account> host_payout_accounts { get; set; }

    public virtual DbSet<booking_refund> booking_refunds { get; set; }

    public virtual DbSet<host_payout_account_view> host_payout_account_views { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder
            .HasPostgresEnum("auth", "aal_level", new[] { "aal1", "aal2", "aal3" })
            .HasPostgresEnum("auth", "code_challenge_method", new[] { "s256", "plain" })
            .HasPostgresEnum("auth", "factor_status", new[] { "unverified", "verified" })
            .HasPostgresEnum("auth", "factor_type", new[] { "totp", "webauthn", "phone", "recovery_code" })
            .HasPostgresEnum("auth", "oauth_authorization_status", new[] { "pending", "approved", "denied", "expired" })
            .HasPostgresEnum("auth", "oauth_client_type", new[] { "public", "confidential" })
            .HasPostgresEnum("auth", "oauth_registration_type", new[] { "dynamic", "manual" })
            .HasPostgresEnum("auth", "oauth_response_type", new[] { "code" })
            .HasPostgresEnum("auth", "one_time_token_type", new[] { "confirmation_token", "reauthentication_token", "recovery_token", "email_change_token_new", "email_change_token_current", "phone_change_token" })
            .HasPostgresEnum("realtime", "action", new[] { "INSERT", "UPDATE", "DELETE", "TRUNCATE", "ERROR" })
            .HasPostgresEnum("realtime", "equality_op", new[] { "eq", "neq", "lt", "lte", "gt", "gte", "in", "like", "ilike", "is", "match", "imatch", "isdistinct" })
            .HasPostgresEnum("storage", "buckettype", new[] { "STANDARD", "ANALYTICS", "VECTOR" })
            .HasPostgresExtension("extensions", "pg_stat_statements")
            .HasPostgresExtension("extensions", "pgcrypto")
            .HasPostgresExtension("extensions", "uuid-ossp")
            .HasPostgresExtension("pg_catalog", "pg_cron")
            .HasPostgresExtension("btree_gist")
            .HasPostgresExtension("vault", "supabase_vault");

        modelBuilder.Entity<host_space_review_summary>(entity =>
        {
            entity.HasNoKey();
            entity.ToView("host_space_review_summary");
        });

        modelBuilder.Entity<user_auth_provider>(entity =>
        {
            entity.HasKey(e => e.id).HasName("pk_user_auth_providers");
            entity.HasIndex(e => e.user_id, "idx_user_auth_providers_user");
            entity.HasIndex(e => new { e.provider, e.provider_user_id }, "uq_user_auth_provider").IsUnique();
            entity.Property(e => e.id).HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.created_at).HasDefaultValueSql("now()");
            entity.Property(e => e.provider).HasMaxLength(50);
            entity.Property(e => e.provider_user_id).HasMaxLength(255);
            entity.Property(e => e.updated_at).HasDefaultValueSql("now()");
            
            entity.Property(e => e.provider)
                  .HasConversion(
                      v => v.ToString(),
                      v => Enum.Parse<AuthProvider>(v));

            entity.HasOne(d => d.user).WithMany(p => p.user_auth_providers)
                .HasPrincipalKey(p => p.user_id)
                .HasForeignKey(d => d.user_id)
                .HasConstraintName("fk_user_auth_providers_profiles");
        });

        modelBuilder.Entity<booking>(entity =>
        {
            entity.HasKey(e => e.id).HasName("bookings_pkey");

            entity.HasIndex(e => new { e.original_start_time, e.original_end_time }, "idx_bookings_original_time");

            entity.HasIndex(e => e.space_id, "idx_bookings_space_id");

            entity.HasIndex(e => e.status, "idx_bookings_status");

            entity.Property(e => e.id).HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.created_at).HasDefaultValueSql("now()");
            entity.Property(e => e.is_created_by_admin).HasDefaultValue(false);
            entity.Property(e => e.is_cancelled_by_admin).HasDefaultValue(false);
            entity.Property(e => e.cancelled_at).HasColumnType("timestamp with time zone");
            entity.Property(e => e.expires_at).HasColumnType("timestamp without time zone");
            entity.Property(e => e.free_extension_minutes_used)
                .HasDefaultValue(0)
                .HasComment("Number of grace-extension minutes used (0-15). Used to exclude grace time from paid-hour progression.");
            entity.Property(e => e.has_used_free_extension)
                .HasDefaultValue(false)
                .HasComment("Indicates if one-time free grace extension is used.");
            entity.Property(e => e.original_duration_minutes).HasComment("Original duration in minutes (used for delta pricing).");
            entity.Property(e => e.original_end_time)
                .HasComment("Initial booking end timestamp. Never update after creation.")
                .HasColumnType("timestamp without time zone");
            entity.Property(e => e.original_start_time)
                .HasComment("Initial booking start timestamp. Never update after creation.")
                .HasColumnType("timestamp without time zone");
            entity.Property(e => e.status);
            entity.Property(e => e.updated_at).HasDefaultValueSql("now()");
            entity.Property(e => e.vehicle_type).HasDefaultValueSql("'car'::text");

            entity.HasOne(d => d.slot).WithMany(p => p.bookings)
                .HasForeignKey(d => d.slot_id)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("bookings_slot_id_fkey");

            entity.HasOne(d => d.space).WithMany(p => p.bookings)
                .HasForeignKey(d => d.space_id)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("bookings_space_id_fkey");

            entity.HasOne(d => d.user).WithMany(p => p.bookings)
                .HasPrincipalKey(p => p.user_id)
                .HasForeignKey(d => d.user_id)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("bookings_user_profile_fkey");

            entity.HasOne(d => d.vehicle).WithMany(p => p.bookings)
                .HasForeignKey(d => d.vehicle_id)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("bookings_vehicle_id_fkey");

            entity.Property(e => e.status).HasConversion(
                v => v.ToString().ToLower(),
                v => Enum.Parse<BookingStatus>(v, true)
            );

            entity.Property(e => e.vehicle_type).HasConversion(
                v => v.ToString().ToLower(),
                v => Enum.Parse<VehicleType>(v, true)
            );

        });

        modelBuilder.Entity<contact_message>(entity =>
        {
            entity.HasKey(e => e.id).HasName("contact_messages_pkey");

            entity.Property(e => e.id).HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.created_at)
                .HasDefaultValueSql("now()")
                .HasColumnType("timestamp with time zone");
            entity.Property(e => e.resolved).HasDefaultValue(false);
        });

        modelBuilder.Entity<host>(entity =>
        {
            entity.HasKey(e => e.id).HasName("hosts_pkey");

            entity.HasIndex(e => e.user_id, "hosts_user_id_key").IsUnique();

            entity.HasIndex(e => e.user_id, "idx_hosts_user_id");

            entity.Property(e => e.id).HasDefaultValueSql("gen_random_uuid()");

            entity.HasOne(d => d.user).WithOne(p => p.host)
                .HasPrincipalKey<profile>(p => p.user_id)
                .HasForeignKey<host>(d => d.user_id)
                .HasConstraintName("fk_hosts_user");
        });

        modelBuilder.Entity<host_payout>(entity =>
        {
            entity.HasKey(e => e.id).HasName("host_payouts_pkey");

            entity.HasIndex(e => e.host_id, "idx_host_payouts_host_id");

            entity.HasIndex(e => e.paid_at, "idx_host_payouts_paid_at");

            entity.Property(e => e.id).HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.amount).HasPrecision(10, 2);
            entity.Property(e => e.created_at).HasDefaultValueSql("now()");

            entity.HasOne(d => d.host).WithMany(p => p.host_payouts)
                .HasForeignKey(d => d.host_id)
                .HasConstraintName("fk_host_payouts_host");
        });

        modelBuilder.Entity<parking_slot>(entity =>
        {
            entity.HasKey(e => e.id).HasName("parking_slots_pkey");

            entity.HasIndex(e => new { e.space_id, e.label }, "parking_slots_space_id_label_key").IsUnique();

            entity.HasIndex(e => new { e.space_id, e.label }, "unique_slot_per_space").IsUnique();

            entity.Property(e => e.id).HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.created_at).HasDefaultValueSql("now()");
            entity.Property(e => e.is_active).HasDefaultValue(true);
            entity.Property(e => e.updated_at).HasDefaultValueSql("now()");

            entity.HasOne(d => d.space).WithMany(p => p.parking_slots)
                .HasForeignKey(d => d.space_id)
                .HasConstraintName("parking_slots_space_id_fkey");

            entity.Property(e => e.vehicle_type).HasConversion(
                v => v.ToString().ToLower(),
                v => Enum.Parse<VehicleType>(v, true)
            );
        });

        modelBuilder.Entity<parking_space>(entity =>
        {
            entity.HasKey(e => e.id).HasName("parking_spaces_pkey");

            entity.HasIndex(e => e.listing_status, "idx_parking_spaces_listing_status");

            entity.HasIndex(e => new { e.user_id, e.listing_status }, "idx_parking_spaces_user_status");

            entity.HasIndex(e => e.user_id, "idx_spaces_host");

            entity.Property(e => e.id).HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.available).HasDefaultValue(true);
            entity.Property(e => e.created_at).HasDefaultValueSql("now()");
            entity.Property(e => e.features).HasDefaultValueSql("'{}'::text[]");
            entity.Property(e => e.image_urls).HasDefaultValueSql("'{}'::text[]");
            entity.Property(e => e.listing_status).HasDefaultValueSql("'pending'::text");
            entity.Property(e => e.reapply_count).HasDefaultValue(0);
            entity.Property(e => e.review_count).HasDefaultValue(0);
            entity.Property(e => e.timezone).HasDefaultValueSql("'Asia/Kolkata'::text");
            entity.Property(e => e.updated_at).HasDefaultValueSql("now()");
            entity.Property(e => e.vehicle_types).HasDefaultValueSql("'{}'::text[]");
            entity.Property(e => e.disabled_reason);
            entity.Property(e => e.disabled_by);
            entity.Property(e => e.disabled_at).HasColumnType("timestamp with time zone");

            entity.HasOne(d => d.city).WithMany(p => p.parking_spaces)
                .HasForeignKey(d => d.city_id)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_parking_spaces_city");

            entity.HasOne(d => d.user).WithMany(p => p.parking_spaces)
                .HasPrincipalKey(p => p.user_id)
                .HasForeignKey(d => d.user_id)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("parking_spaces_user_profile_fkey");
        });

        modelBuilder.Entity<parking_space_update_request>(entity =>
        {
            entity.HasKey(e => e.id).HasName("parking_space_update_requests_pkey");

            entity.Property(e => e.id).HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.created_at).HasDefaultValueSql("now()");
            entity.Property(e => e.status).HasDefaultValueSql("'PENDING'::text");

            entity.HasOne(d => d.space).WithMany(p => p.parking_space_update_requests)
                .HasForeignKey(d => d.space_id)
                .HasConstraintName("parking_space_update_requests_space_id_fkey");
        });

        modelBuilder.Entity<payment>(entity =>
        {
            entity.HasKey(e => e.id).HasName("payments_pkey");

            entity.HasIndex(e => e.booking_id, "idx_payment_booking");

            entity.HasIndex(e => e.status, "idx_payment_status");

            entity.HasIndex(e => e.user_id, "idx_payment_user");

            entity.HasIndex(e => new { e.status, e.created_at }, "idx_payments_status_created_at");

            entity.Property(e => e.id).HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.base_price).HasPrecision(10, 2);
            entity.Property(e => e.created_at).HasDefaultValueSql("now()");
            entity.Property(e => e.currency).HasDefaultValueSql("'INR'::text");
            entity.Property(e => e.discount_amount).HasDefaultValueSql("0");
            entity.Property(e => e.gateway_name).HasDefaultValueSql("'razorpay'::text");
            entity.Property(e => e.gst_amount).HasPrecision(10, 2);
            entity.Property(e => e.host_commission).HasPrecision(10, 2);
            entity.Property(e => e.host_payout).HasPrecision(10, 2);
            entity.Property(e => e.platform_fee).HasPrecision(10, 2);
            entity.Property(e => e.refund_amount).HasDefaultValueSql("0");
            entity.Property(e => e.total_payable).HasPrecision(10, 2);

            entity.HasOne(d => d.booking).WithMany(p => p.payments)
                .HasForeignKey(d => d.booking_id)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("payments_booking_id_fkey");

            entity.Property(e => e.status).HasConversion(
                v => v.ToString().ToLower(),
                v => Enum.Parse<PaymentStatus>(v, true));
        });

        modelBuilder.Entity<profile>(entity =>
        {
            entity.HasKey(e => e.id).HasName("profiles_pkey");

            entity.HasIndex(e => e.email, "profiles_email_unique").IsUnique();

            entity.HasIndex(e => e.user_id, "profiles_user_id_key").IsUnique();

            entity.Property(e => e.id).HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.created_at).HasDefaultValueSql("now()");
            entity.Property(e => e.current_status).HasDefaultValueSql("'ACTIVE'::text");
            entity.Property(e => e.full_name).HasDefaultValueSql("''::text");
            entity.Property(e => e.is_host).HasDefaultValue(false);
            entity.Property(e => e.is_adult).HasDefaultValue(false);
            entity.Property(e => e.is_phone_verified).HasDefaultValue(false);
            entity.Property(e => e.status_updated_on).HasDefaultValueSql("now()");
            entity.Property(e => e.updated_at).HasDefaultValueSql("now()");
        });

        modelBuilder.Entity<review>(entity =>
        {
            entity.HasKey(e => e.id).HasName("reviews_pkey");

            entity.HasIndex(e => e.booking_id, "idx_reviews_booking_id");

            entity.HasIndex(e => new { e.space_id, e.created_at }, "idx_reviews_space_created").IsDescending(false, true);

            entity.HasIndex(e => new { e.space_id, e.user_id }, "idx_reviews_space_user");

            entity.HasIndex(e => new { e.space_id, e.user_id, e.updated_at }, "idx_reviews_space_user_updated").IsDescending(false, false, true);

            entity.HasIndex(e => e.user_id, "idx_reviews_user_id");

            entity.HasIndex(e => e.booking_id, "reviews_booking_unique").IsUnique();

            entity.HasIndex(e => new { e.space_id, e.user_id }, "reviews_space_user_unique").IsUnique();

            entity.Property(e => e.id).HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.created_at).HasDefaultValueSql("now()");
            entity.Property(e => e.updated_at).HasDefaultValueSql("now()");

            entity.HasOne(d => d.booking).WithOne(p => p.review)
                .HasForeignKey<review>(d => d.booking_id)
                .HasConstraintName("reviews_booking_id_fkey");

            entity.HasOne(d => d.space).WithMany(p => p.reviews)
                .HasForeignKey(d => d.space_id)
                .HasConstraintName("reviews_space_id_fkey");

            entity.HasOne(d => d.user).WithMany(p => p.reviews)
                .HasPrincipalKey(p => p.user_id)
                .HasForeignKey(d => d.user_id)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("reviews_user_fk");
        });

        modelBuilder.Entity<user_role>(entity =>
        {
            entity.HasKey(e => e.id).HasName("user_roles_pkey");
            entity.HasIndex(e => new { e.user_id, e.role }, "user_roles_user_id_role_key").IsUnique();
            entity.Property(e => e.id).HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.assigned_by);
            entity.Property(e => e.created_at).HasDefaultValueSql("now()");
            entity.Property(e => e.role).HasConversion(
                v => v.ToString().ToLower(),
                v => Enum.Parse<UserRoles>(v, true)
            );
        });

        modelBuilder.Entity<user_status_history>(entity =>
        {
            entity.HasKey(e => e.id).HasName("user_status_history_pkey");

            entity.ToTable("user_status_history");

            entity.Property(e => e.id).HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.created_at).HasDefaultValueSql("now()");
        });

        modelBuilder.Entity<vehicle>(entity =>
        {
            entity.HasKey(e => e.id).HasName("vehicles_pkey");

            entity.HasIndex(e => e.registration_number, "idx_vehicle_reg_unique").IsUnique();

            entity.Property(e => e.id).HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.brand_model).HasDefaultValueSql("''::text");
            entity.Property(e => e.created_at).HasDefaultValueSql("now()");
            entity.Property(e => e.updated_at).HasDefaultValueSql("now()");

             entity.Property(e => e.vehicle_type)
                   .HasConversion(
                        v => v.ToString().ToLower(),
                        v => Enum.Parse<VehicleType>(v, true));
        });

        modelBuilder.Entity<space_latest_review>(entity =>
        {
            entity.HasNoKey();
            entity.ToView("space_latest_reviews");
        });

        modelBuilder.Entity<space_reviewer_summary>(entity =>
        {
            entity.HasNoKey();
            entity.ToView("space_reviewers_summary");
            entity.Property(e => e.avg_rating).HasPrecision(2, 1);
        });

        modelBuilder.Entity<city>(entity =>
        {
            entity.HasKey(e => e.id).HasName("cities_pkey");
            entity.HasIndex(e => e.aliases, "idx_cities_aliases").HasMethod("gin");
            entity.HasIndex(e => e.is_active, "idx_cities_is_active");
            entity.HasIndex(e => e.name, "idx_cities_name");
            entity.HasIndex(e => e.state_id, "idx_cities_state_id");
            entity.HasIndex(e => new { e.state_id, e.name }, "uq_cities_state_name").IsUnique();
            entity.Property(e => e.id).HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.aliases).HasDefaultValueSql("'{}'::text[]");
            entity.Property(e => e.created_at).HasDefaultValueSql("now()");
            entity.Property(e => e.is_active).HasDefaultValue(true);
            entity.Property(e => e.latitude).HasPrecision(10, 8);
            entity.Property(e => e.longitude).HasPrecision(11, 8);
            entity.Property(e => e.name).HasMaxLength(150);
            entity.Property(e => e.source).HasMaxLength(100);
            entity.Property(e => e.source_reference_code).HasMaxLength(100);
            entity.Property(e => e.updated_at).HasDefaultValueSql("now()");

            entity.HasOne(d => d.state).WithMany(p => p.cities)
                .HasForeignKey(d => d.state_id)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_cities_state");
        });

        modelBuilder.Entity<state>(entity =>
        {
            entity.HasKey(e => e.id).HasName("states_pkey");
            entity.HasIndex(e => e.is_active, "idx_states_is_active");
            entity.HasIndex(e => e.name, "uq_states_name").IsUnique();

            entity.Property(e => e.id).HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.code).HasMaxLength(20);
            entity.Property(e => e.created_at).HasDefaultValueSql("now()");
            entity.Property(e => e.is_active).HasDefaultValue(true);
            entity.Property(e => e.name).HasMaxLength(150);
            entity.Property(e => e.source).HasMaxLength(100);
            entity.Property(e => e.source_reference_code).HasMaxLength(100);
            entity.Property(e => e.updated_at).HasDefaultValueSql("now()");
        });

        modelBuilder.Entity<verification_checklist_item>(entity =>
        {
            entity.ToTable("verification_checklist_items");

            entity.HasKey(e => e.id);

            entity.Property(e => e.id).HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.label).IsRequired();
            entity.Property(e => e.category).IsRequired();
            entity.Property(e => e.is_mandatory).HasDefaultValue(true);
            entity.Property(e => e.is_active).HasDefaultValue(true);
            entity.Property(e => e.sort_order).HasDefaultValue(0);
            entity.Property(e => e.created_at)
                .HasDefaultValueSql("now()")
                .HasColumnType("timestamp with time zone");
        });

        modelBuilder.Entity<parking_space_verification_item>(entity =>
        {
            entity.ToTable("parking_space_verification_items");

            entity.HasKey(e => new { e.space_id, e.item_id });

            entity.Property(e => e.state).IsRequired();
            entity.Property(e => e.verified_at)
                .HasDefaultValueSql("now()")
                .HasColumnType("timestamp with time zone");

            entity.HasOne<parking_space>()
                .WithMany()
                .HasForeignKey(e => e.space_id)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne<verification_checklist_item>()
                .WithMany()
                .HasForeignKey(e => e.item_id)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<banner>(entity =>
        {
            entity.HasKey(e => e.id).HasName("banners_pkey");

            entity.HasIndex(e => new { e.is_active, e.start_date, e.end_date, e.display_order }, "ix_banners_public");

            entity.Property(e => e.id).HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.title).IsRequired();
            entity.Property(e => e.banner_type).HasDefaultValueSql("'offer'::text");
            entity.Property(e => e.display_order).HasDefaultValue(0);
            entity.Property(e => e.is_active).HasDefaultValue(true);

            entity.Property(e => e.start_date).HasColumnType("timestamp with time zone");
            entity.Property(e => e.end_date).HasColumnType("timestamp with time zone");
            entity.Property(e => e.created_at)
                .HasDefaultValueSql("now()")
                .HasColumnType("timestamp with time zone");
            entity.Property(e => e.updated_at).HasColumnType("timestamp with time zone");
        });

        modelBuilder.Entity<pricing_setting>(entity =>
        {
            entity.ToTable("pricing_settings");

            entity.HasKey(e => e.id);

            entity.Property(e => e.id).ValueGeneratedOnAdd();
            entity.Property(e => e.host_commission_percent)
                .HasPrecision(5, 2);
            entity.Property(e => e.service_fee_enabled)
                .HasDefaultValue(false);
            entity.Property(e => e.service_fee_percent)
                .HasPrecision(5, 2)
                .HasDefaultValue(0m);
            entity.Property(e => e.gst_enabled)
                .HasDefaultValue(false);
            entity.Property(e => e.gst_percent)
                .HasPrecision(5, 2)
                .HasDefaultValue(0m);
            entity.Property(e => e.reason).IsRequired();
            entity.Property(e => e.changed_by);
            entity.Property(e => e.changed_at)
                .HasDefaultValueSql("now()")
                .HasColumnType("timestamp with time zone");
        });

        modelBuilder.Entity<company_setting>(entity =>
        {
            entity.ToTable("company_settings");

            entity.HasKey(e => e.id);

            entity.Property(e => e.id).ValueGeneratedNever();
            entity.Property(e => e.legal_name).IsRequired();
            entity.Property(e => e.cin).IsRequired();
            entity.Property(e => e.gstin).IsRequired();
            entity.Property(e => e.address).IsRequired();
            entity.Property(e => e.state_name).IsRequired();
            entity.Property(e => e.city_name).IsRequired();
            entity.Property(e => e.pincode).IsRequired();
            entity.Property(e => e.support_email).IsRequired();
            entity.Property(e => e.support_phone).IsRequired();
            entity.Property(e => e.website);
            entity.Property(e => e.updated_by).IsRequired();
            entity.Property(e => e.updated_at)
                .HasDefaultValueSql("now()")
                .HasColumnType("timestamp with time zone");
        });

        modelBuilder.Entity<host_settlement>(entity =>
        {
            entity.ToTable("host_settlements");

            entity.HasKey(e => e.id).HasName("host_settlements_pkey");

            entity.HasIndex(e => new { e.host_id, e.created_at }, "ix_hs_host_created")
                .IsDescending(false, true);
            entity.HasIndex(e => new { e.status, e.created_at }, "ix_hs_status_created")
                .IsDescending(false, true);

            entity.Property(e => e.id)
                .HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.status)
                .IsRequired()
                .IsConcurrencyToken();
            entity.Property(e => e.through_date)
                .HasColumnType("date");
            entity.Property(e => e.base_total)
                .HasPrecision(12, 2);
            entity.Property(e => e.commission_total)
                .HasPrecision(12, 2);
            entity.Property(e => e.payout_total)
                .HasPrecision(12, 2);
            entity.Property(e => e.created_at)
                .HasDefaultValueSql("now()")
                .HasColumnType("timestamp with time zone");
            entity.Property(e => e.paid_at)
                .HasColumnType("timestamp with time zone");
            entity.Property(e => e.hold_reason);
            entity.Property(e => e.held_by);
            entity.Property(e => e.held_at)
                .HasColumnType("timestamp with time zone");
            entity.Property(e => e.released_by);
            entity.Property(e => e.released_at)
                .HasColumnType("timestamp with time zone");

            entity.Property(e => e.status).HasConversion(
                v => v.ToString().ToLower(),
                v => Enum.Parse<PayoutStatus>(v, true)
            );
        });

        modelBuilder.Entity<host_settlement_item>(entity =>
        {
            entity.ToTable("host_settlement_items");

            entity.HasKey(e => e.payment_id)
                .HasName("host_settlement_items_pkey");

            entity.HasIndex(e => e.settlement_id, "ix_hsi_settlement");

            entity.Property(e => e.base_price)
                .HasPrecision(12, 2);
            entity.Property(e => e.host_commission)
                .HasPrecision(12, 2);
            entity.Property(e => e.host_payout)
                .HasPrecision(12, 2);

            entity.HasOne<host_settlement>()
                .WithMany()
                .HasForeignKey(e => e.settlement_id)
                .OnDelete(DeleteBehavior.NoAction)
                .HasConstraintName("host_settlement_items_settlement_id_fkey");

            entity.HasOne<payment>()
                .WithMany()
                .HasForeignKey(e => e.payment_id)
                .OnDelete(DeleteBehavior.NoAction)
                .HasConstraintName("host_settlement_items_payment_id_fkey");
        });

        modelBuilder.Entity<host_payout_account>(entity =>
        {
            entity.ToTable("host_payout_accounts");

            entity.HasKey(e => e.user_id)
                .HasName("host_payout_accounts_pkey");

            entity.Property(e => e.user_id)
                .ValueGeneratedNever();
            entity.Property(e => e.account_holder)
                .IsRequired();
            entity.Property(e => e.account_number_enc)
                .IsRequired();
            entity.Property(e => e.account_last4)
                .IsRequired()
                .HasMaxLength(4);
            entity.Property(e => e.ifsc)
                .IsRequired();
            entity.Property(e => e.upi_id);
            entity.Property(e => e.pan_enc)
                .IsRequired();
            entity.Property(e => e.pan_last4)
                .IsRequired()
                .HasMaxLength(4);
            entity.Property(e => e.created_at)
                .HasDefaultValueSql("now()")
                .HasColumnType("timestamp with time zone");
            entity.Property(e => e.updated_at)
                .HasDefaultValueSql("now()")
                .HasColumnType("timestamp with time zone");
        });

        modelBuilder.Entity<booking_refund>(entity =>
        {
            entity.ToTable("booking_refunds");

            entity.HasKey(e => e.payment_id).HasName("booking_refunds_pkey");

            entity.HasIndex(e => new { e.status, e.requested_at }, "ix_br_status_requested")
                .IsDescending(false, true);
            entity.HasIndex(e => e.booking_id, "ix_br_booking");

            entity.Property(e => e.payment_id).ValueGeneratedNever();
            entity.Property(e => e.amount).HasPrecision(12, 2);
            entity.Property(e => e.status)
                .IsRequired()
                .IsConcurrencyToken();
            entity.Property(e => e.requested_at)
                .HasDefaultValueSql("now()")
                .HasColumnType("timestamp with time zone");
            entity.Property(e => e.processed_at)
                .HasColumnType("timestamp with time zone");

            entity.Property(e => e.status).HasConversion(
                v => v.ToString().ToLower(),
                v => Enum.Parse<RefundStatus>(v, true)
            );

            entity.HasOne<payment>()
                .WithMany()
                .HasForeignKey(e => e.payment_id)
                .OnDelete(DeleteBehavior.NoAction)
                .HasConstraintName("booking_refunds_payment_id_fkey");

            entity.HasOne<booking>()
                .WithMany()
                .HasForeignKey(e => e.booking_id)
                .OnDelete(DeleteBehavior.NoAction)
                .HasConstraintName("booking_refunds_booking_id_fkey");
        });

        modelBuilder.Entity<host_payout_account_view>(entity =>
        {
            entity.ToTable("host_payout_account_views");

            entity.HasKey(e => e.id)
                .HasName("host_payout_account_views_pkey");

            entity.Property(e => e.id)
                .UseIdentityAlwaysColumn();
            entity.Property(e => e.host_id)
                .IsRequired();
            entity.Property(e => e.viewed_by)
                .IsRequired();
            entity.Property(e => e.settlement_id);
            entity.Property(e => e.viewed_at)
                .HasDefaultValueSql("now()")
                .HasColumnType("timestamp with time zone");
            entity.HasIndex(e => new { e.host_id, e.viewed_at })
                .HasDatabaseName("ix_hpav_host")
                .IsDescending(false, true);
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
